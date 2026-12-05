import * as THREE from 'three';
import { MapControls } from 'three/examples/jsm/controls/MapControls.js';
import { Line2 } from 'three/examples/jsm/lines/Line2.js';
import { LineGeometry } from 'three/examples/jsm/lines/LineGeometry.js';
import { LineMaterial } from 'three/examples/jsm/lines/LineMaterial.js';
import { channel, layersAt, type ChannelId, type Rgb } from './channels';
import { findHits } from './hits';
import { lapEnd, type Lap, type Spot } from './lap';

/**
 * 3D telemetry over the track (ADR-0025): the road comes from the driven line of a lap, and
 * "curtains" stand along its edge. A curtain's height is a channel (pedals, balance, rpm…) and its
 * colour says what the value means; several channels can stand at once, each with a solid line on
 * top in its own colour (owner, 2026-11-28), so they still read where they overlap. Lap A fills the
 * curtains; lap B, when given, is a dashed line at its own height, matched to lap A by the share of
 * the lap run. Two small cars, one per lap, show where each was at the same moment.
 *
 * Side by side (owner, 2026-11-28): lap A on the left and lap B on the right, each with its own
 * curtains, seen through one camera, so turning and zooming move both alike.
 *
 * Coordinates as in src/tracks/scene3d.ts: game x → X, game y → Y, game z → −Z.
 */

/** The width of the line on top of each curtain, in screen pixels. */
const TOP_LINE_PX = 1.6;

export const LAP_A_COLOR = '#4aa3ff';
export const LAP_B_COLOR = '#ff9a3d';
const ROAD_HALF_WIDTH = 6;

/** Where the two cars are, and the point of the track being compared (a distance of lap A). */
export interface Cursor {
  a: Spot;
  b?: Spot;
  /** The compared point, as a distance into lap A. */
  dA: number;
}

export interface Telemetry3D {
  setLaps(a: Lap, b?: Lap): void;
  setChannels(ids: readonly ChannelId[]): void;
  /** Per channel, the value below which its curtain shows nothing (see LIMITS in channels.ts). */
  setLimits(limits: Partial<Record<ChannelId, number>>): void;
  /** The orange marks where a lap hit a wall (see hits.ts). */
  setHits(on: boolean): void;
  /** Lap A on the left, lap B on the right (only with two laps). */
  setSplit(on: boolean): void;
  setCursor(cursor: Cursor | null): void;
  destroy(): void;
}

interface Frame {
  /** Point on the driven line, and the curtain's foot on the road edge. */
  p: THREE.Vector3;
  foot: THREE.Vector3;
  left: THREE.Vector3;
}

/** One picture of the track: its own scene, the lap whose curtains it fills, and the other lap's lines. */
interface Stage {
  scene: THREE.Scene;
  track: THREE.Group;
  curtain: THREE.Group;
  cursor: THREE.Group;
  /** The wall hits of the laps shown here. */
  hits: THREE.Group;
  cars: { a: CarMark; b: CarMark };
  /** The lap that fills the curtains and lays the road. */
  main?: Lap;
  /** The lap drawn as dashed lines on the same curtains (only when not side by side). */
  other?: Lap;
  frames: Frame[];
}

/** A car on the track: an arrow along the way it drives and its letter, always the same size on screen. */
interface CarMark {
  arrow: THREE.Sprite;
  letter: THREE.Sprite;
  heading: number;
}

export function mountTelemetry3D(canvas: HTMLCanvasElement): Telemetry3D {
  const renderer = new THREE.WebGLRenderer({ canvas, antialias: true, alpha: false });
  renderer.setPixelRatio(Math.min(2, window.devicePixelRatio));
  renderer.outputColorSpace = THREE.SRGBColorSpace;

  const camera = new THREE.PerspectiveCamera(45, 1, 1, 20000);
  const controls = new MapControls(camera, canvas);
  controls.enableDamping = true;
  controls.dampingFactor = 0.12;
  controls.maxPolarAngle = Math.PI * 0.48;

  const arrowTexture = { a: arrowPicture(LAP_A_COLOR), b: arrowPicture(LAP_B_COLOR) };
  const letterTexture = { a: letterPicture('A', LAP_A_COLOR), b: letterPicture('B', LAP_B_COLOR) };
  const hitTexture = { main: hitPicture(true), other: hitPicture(false) };
  const stages = [makeStage(), makeStage()];

  let lapA: Lap | undefined;
  let lapB: Lap | undefined;
  let height = 12;
  let span = 500;
  // The curtains' top lines are drawn in screen pixels: each needs the size of the view it is in.
  const lineMaterials = new Set<LineMaterial>();
  let split = false;
  let channels: readonly ChannelId[] = ['pedals'];
  let limits: Partial<Record<ChannelId, number>> = {};
  let showHits = true;
  let cursor: Cursor | null = null;
  /** The track the camera was last pointed at. */
  let framed: { x: number; z: number; span: number } | undefined;
  let raf = 0;
  let disposed = false;

  function makeStage(): Stage {
    const scene = new THREE.Scene();
    scene.background = new THREE.Color('#15171a');
    scene.fog = new THREE.Fog('#15171a', 800, 4000);
    scene.add(new THREE.HemisphereLight('#dfe8f0', '#30343a', 1.4));
    const sun = new THREE.DirectionalLight('#ffffff', 1.2);
    sun.position.set(300, 600, 200);
    scene.add(sun);
    const track = new THREE.Group();
    const curtain = new THREE.Group();
    const cursorGroup = new THREE.Group();
    cursorGroup.visible = false;
    const hits = new THREE.Group();
    const cars = { a: makeCar('a'), b: makeCar('b') };
    scene.add(
      track,
      curtain,
      cursorGroup,
      hits,
      cars.a.arrow,
      cars.a.letter,
      cars.b.arrow,
      cars.b.letter,
    );
    return { scene, track, curtain, cursor: cursorGroup, hits, cars, frames: [] };
  }

  function makeCar(which: 'a' | 'b'): CarMark {
    const arrow = new THREE.Sprite(
      new THREE.SpriteMaterial({
        map: arrowTexture[which],
        sizeAttenuation: false,
        depthTest: false,
        transparent: true,
        fog: false,
      }),
    );
    arrow.scale.set(0.06, 0.06, 1);
    arrow.renderOrder = 20;
    const letter = new THREE.Sprite(
      new THREE.SpriteMaterial({
        map: letterTexture[which],
        sizeAttenuation: false,
        depthTest: false,
        transparent: true,
        fog: false,
      }),
    );
    letter.scale.set(0.032, 0.032, 1);
    // Above the arrow on the screen, whatever the zoom: A's tag to the left, B's to the right, so
    // both read when the cars are side by side.
    letter.center.set(which === 'a' ? 1.05 : -0.05, -0.75);
    letter.renderOrder = 21;
    arrow.visible = letter.visible = false;
    return { arrow, letter, heading: 0 };
  }

  function clear(group: THREE.Group) {
    for (const child of [...group.children]) {
      group.remove(child);
      child.traverse((o) => {
        const mesh = o as THREE.Mesh;
        mesh.geometry?.dispose();
        const material = mesh.material as THREE.Material | THREE.Material[] | undefined;
        if (Array.isArray(material)) material.forEach((m) => m.dispose());
        else material?.dispose();
        if (material instanceof LineMaterial) lineMaterials.delete(material);
      });
    }
  }

  function buildFrames(lap: Lap): Frame[] {
    const xs = lap.col('x');
    const ys = lap.col('y');
    const zs = lap.col('z');
    const points = Array.from(
      { length: lap.length },
      (_, i) => new THREE.Vector3(xs[i], ys[i], -zs[i]!),
    );
    return points.map((p, i) => {
      const before = points[Math.max(0, i - 2)]!;
      const after = points[Math.min(points.length - 1, i + 2)]!;
      const dir = new THREE.Vector3(after.x - before.x, 0, after.z - before.z);
      if (dir.lengthSq() < 1e-6) dir.set(1, 0, 0);
      dir.normalize();
      const left = new THREE.Vector3(dir.z, 0, -dir.x);
      const foot = p.clone().addScaledVector(left, ROAD_HALF_WIDTH + 0.5);
      return { p, foot, left };
    });
  }

  /** A flat strip along the frames, from `inner` to `outer` metres to the left (negative = right). */
  function strip(frames: Frame[], inner: number, outer: number, lift: number, color: string) {
    const positions: number[] = [];
    for (const f of frames) {
      const a = f.p.clone().addScaledVector(f.left, inner);
      const b = f.p.clone().addScaledVector(f.left, outer);
      positions.push(a.x, a.y + lift, a.z, b.x, b.y + lift, b.z);
    }
    const geometry = new THREE.BufferGeometry();
    geometry.setAttribute('position', new THREE.Float32BufferAttribute(positions, 3));
    geometry.setIndex(ladder(frames.length));
    geometry.computeVertexNormals();
    return new THREE.Mesh(
      geometry,
      new THREE.MeshStandardMaterial({ color, roughness: 0.95, side: THREE.DoubleSide }),
    );
  }

  function edgeLine(frames: Frame[], offset: number, color: string): THREE.Line {
    const points = frames.map((f) =>
      f.p
        .clone()
        .addScaledVector(f.left, offset)
        .add(new THREE.Vector3(0, 0.12, 0)),
    );
    return new THREE.Line(
      new THREE.BufferGeometry().setFromPoints(points),
      new THREE.LineBasicMaterial({ color }),
    );
  }

  function buildTrack(stage: Stage) {
    clear(stage.track);
    const main = stage.main;
    if (!main) return;
    const all = buildFrames(main);
    // A circuit ends where it starts: close the road so no gap shows at the line.
    const closed = all[0]!.p.distanceTo(all[all.length - 1]!.p) < 30;
    const road = closed ? [...all, all[0]!] : all;
    stage.track.add(strip(road, -28, 28, -0.4, '#1e2622'));
    stage.track.add(strip(road, -ROAD_HALF_WIDTH, ROAD_HALF_WIDTH, 0, '#33363a'));
    stage.track.add(
      edgeLine(road, ROAD_HALF_WIDTH, '#8a8f94'),
      edgeLine(road, -ROAD_HALF_WIDTH, '#8a8f94'),
    );
    stage.frames = all;

    // The driven line of each lap shown here, flat on the road.
    stage.track.add(drivenLine(main, main === lapB ? LAP_B_COLOR : LAP_A_COLOR));
    if (stage.other) stage.track.add(drivenLine(stage.other, LAP_B_COLOR));

    const start = all[0]!;
    const flag = label('S/F', '#caff02');
    flag.position.copy(start.foot).add(new THREE.Vector3(0, height + 4, 0));
    stage.track.add(flag);
    stage.track.add(
      new THREE.Line(
        new THREE.BufferGeometry().setFromPoints([
          start.foot,
          start.foot.clone().add(new THREE.Vector3(0, height + 2, 0)),
        ]),
        new THREE.LineBasicMaterial({ color: '#caff02' }),
      ),
    );
  }

  function drivenLine(lap: Lap, color: string): THREE.Line {
    const xs = lap.col('x');
    const ys = lap.col('y');
    const zs = lap.col('z');
    const points = Array.from(
      { length: lap.length },
      (_, i) => new THREE.Vector3(xs[i], ys[i]! + 0.15, -zs[i]!),
    );
    return new THREE.Line(
      new THREE.BufferGeometry().setFromPoints(points),
      new THREE.LineBasicMaterial({ color, transparent: true, opacity: 0.7 }),
    );
  }

  function buildCurtains(stage: Stage) {
    clear(stage.curtain);
    const main = stage.main;
    if (!main) return;
    const frames = stage.frames;
    const maxSpeed = Math.max(maxOf(main.col('speed')), lapB ? maxOf(lapB.col('speed')) : 0, 1);
    const all = lapA ? Math.max(maxSpeed, maxOf(lapA.col('speed'))) : maxSpeed;
    const scale = { maxSpeed: all, limits };
    // Every layer of every channel on: fainter fills when several stand together.
    const layers = channels.flatMap((id) => {
      const def = channel(id);
      const readings = frames.map((_, i) => layersAt(def, main, i, scale));
      const count = readings[0]?.length ?? 1;
      return Array.from({ length: count }, (_, k) => ({ id, k, readings }));
    });
    const fillAlpha = layers.length > 2 ? 0.45 : layers.length > 1 ? 0.6 : 0.85;
    layers.forEach(({ id, k, readings }, order) => {
      const positions: number[] = [];
      const colors: number[] = [];
      const tops: number[] = [];
      const topColors: number[] = [];
      frames.forEach((f, i) => {
        const r = readings[i]![k]!;
        const top = f.foot.clone().add(new THREE.Vector3(0, r.h * height, 0));
        tops.push(top.x, top.y, top.z);
        // A touch lighter than the fill, so the edge reads where curtains overlap.
        topColors.push(...lighter(r.color, 0.25));
        positions.push(f.foot.x, f.foot.y, f.foot.z, top.x, top.y, top.z);
        colors.push(...r.color, 0.18, ...r.color, fillAlpha);
      });
      const geometry = new THREE.BufferGeometry();
      geometry.setAttribute('position', new THREE.Float32BufferAttribute(positions, 3));
      geometry.setAttribute('color', new THREE.Float32BufferAttribute(colors, 4));
      geometry.setIndex(ladder(frames.length));
      const fill = new THREE.Mesh(
        geometry,
        new THREE.MeshBasicMaterial({
          vertexColors: true,
          transparent: true,
          side: THREE.DoubleSide,
          depthWrite: false,
        }),
      );
      fill.renderOrder = order;
      // The line on top: thin (1.5 px on the screen at any zoom) but solid, in the colour of the
      // value there. The owner found the first one, a band in metres, far too thick (2026-11-29).
      const topGeometry = new LineGeometry();
      topGeometry.setPositions(tops);
      topGeometry.setColors(topColors);
      const topMaterial = new LineMaterial({
        vertexColors: true,
        linewidth: TOP_LINE_PX,
        worldUnits: false,
      });
      lineMaterials.add(topMaterial);
      const topLine = new Line2(topGeometry, topMaterial);
      topLine.computeLineDistances();
      topLine.renderOrder = 10 + order;
      stage.curtain.add(fill, topLine);

      // The other lap at the same points (by the share of each lap run), dashed, a little lighter.
      const other = stage.other;
      if (other) {
        const total = lapEnd(main);
        const totalOther = lapEnd(other);
        const ds = main.col('d');
        const index = nearestIndex(other);
        const def = channel(id);
        const points: THREE.Vector3[] = [];
        const pointColors: number[] = [];
        frames.forEach((f, i) => {
          const r = layersAt(def, other, index((ds[i]! / total) * totalOther), scale)[k];
          const h = r?.h ?? 0;
          points.push(f.foot.clone().add(new THREE.Vector3(0, h * height, 0)));
          const c = lighter(r?.color ?? [1, 1, 1]);
          pointColors.push(c[0], c[1], c[2]);
        });
        const dashed = new THREE.Line(
          new THREE.BufferGeometry()
            .setFromPoints(points)
            .setAttribute('color', new THREE.Float32BufferAttribute(pointColors, 3)),
          new THREE.LineDashedMaterial({
            vertexColors: true,
            dashSize: Math.max(2, span * 0.006),
            gapSize: Math.max(1.5, span * 0.004),
          }),
        );
        dashed.computeLineDistances();
        dashed.renderOrder = 30 + order;
        stage.curtain.add(dashed);
      }
    });
  }

  /**
   * An orange burst where a lap hit a wall (owner, 2026-12-04: "um ícone laranja de um choque"): solid
   * for the lap that fills the curtains, an outline for the dashed lap. Always the same size on the
   * screen and never hidden behind a curtain.
   */
  function buildHits(stage: Stage) {
    clear(stage.hits);
    if (!showHits) return;
    const lift = Math.max(0.8, height * 0.06);
    const add = (lap: Lap, solid: boolean) => {
      const xs = lap.col('x');
      const ys = lap.col('y');
      const zs = lap.col('z');
      for (const hit of findHits(lap)) {
        const mark = new THREE.Sprite(
          new THREE.SpriteMaterial({
            map: solid ? hitTexture.main : hitTexture.other,
            sizeAttenuation: false,
            depthTest: false,
            transparent: true,
            // Bright at any distance: the scene's fog would fade it into the ground on a long route.
            fog: false,
          }),
        );
        mark.scale.set(0.042, 0.042, 1);
        mark.renderOrder = 19;
        mark.position.set(xs[hit.i]!, ys[hit.i]! + lift, -zs[hit.i]!);
        stage.hits.add(mark);
      }
    };
    if (stage.main) add(stage.main, true);
    if (stage.other) add(stage.other, false);
  }

  function buildCursor(stage: Stage) {
    clear(stage.cursor);
    const mat = new THREE.LineBasicMaterial({ color: '#ffffff', depthTest: false });
    const line = new THREE.Line(
      new THREE.BufferGeometry().setFromPoints([
        new THREE.Vector3(0, 0, 0),
        new THREE.Vector3(0, height * 1.15, 0),
      ]),
      mat,
    );
    line.renderOrder = 15;
    const dot = new THREE.Mesh(
      new THREE.SphereGeometry(Math.max(0.6, height * 0.06), 16, 12),
      new THREE.MeshBasicMaterial({ color: '#ffffff' }),
    );
    stage.cursor.add(line, dot);
  }

  function frameCamera() {
    const frames = stages[0]!.frames;
    const box = new THREE.Box3().setFromPoints(frames.map((f) => f.p));
    const center = box.getCenter(new THREE.Vector3());
    const size = box.getSize(new THREE.Vector3());
    const s = Math.max(size.x, size.z, 100);
    camera.position.set(center.x + s * 0.1, center.y + s * 0.38, center.z + s * 0.8);
    controls.target.copy(center);
    controls.update();
  }

  /** Which lap each stage shows: one stage with both laps, or one per lap side by side. */
  function rebuild() {
    const sideBySide = split && !!lapB;
    stages[0]!.main = lapA;
    stages[0]!.other = sideBySide ? undefined : lapB;
    stages[1]!.main = sideBySide ? lapB : undefined;
    stages[1]!.other = undefined;
    for (const stage of stages) {
      buildTrack(stage);
      buildCurtains(stage);
      buildHits(stage);
      buildCursor(stage);
    }
    placeCursor();
  }

  function placeCursor() {
    for (const [n, stage] of stages.entries()) {
      const main = stage.main;
      const show = !!cursor && !!main && stage.frames.length > 0 && (n === 0 || (split && !!lapB));
      stage.cursor.visible = show;
      for (const which of ['a', 'b'] as const) {
        const spot = which === 'a' ? cursor?.a : cursor?.b;
        const mark = stage.cars[which];
        mark.arrow.visible = mark.letter.visible = show && !!spot;
        if (!show || !spot) continue;
        const lift = Math.max(1.2, height * 0.08);
        mark.arrow.position.set(spot.x, spot.y + lift, -spot.z);
        mark.letter.position.copy(mark.arrow.position);
        mark.heading = spot.heading;
      }
      if (!show || !cursor || !main || !lapA) continue;
      // The compared point: lap A's distance, or the same share of lap B on B's own track.
      const d = main === lapA ? cursor.dA : (cursor.dA / lapEnd(lapA)) * lapEnd(main);
      const i = Math.min(stage.frames.length - 1, nearestIndex(main)(d));
      stage.cursor.position.copy(stage.frames[i]!.foot);
    }
  }

  /** The arrows turn with the camera: they point the way each car drives, as seen on the screen. */
  function aimArrows(stage: Stage, width: number, h: number) {
    for (const mark of [stage.cars.a, stage.cars.b]) {
      if (!mark.arrow.visible) continue;
      const p = mark.arrow.position.clone();
      // Heading is in game coordinates (x, z); the scene's z is the game's −z.
      const ahead = p
        .clone()
        .add(new THREE.Vector3(Math.cos(mark.heading) * 8, 0, -Math.sin(mark.heading) * 8));
      const a = p.project(camera);
      const b = ahead.project(camera);
      const angle = Math.atan2((b.y - a.y) * h, (b.x - a.x) * width);
      (mark.arrow.material as THREE.SpriteMaterial).rotation = angle - Math.PI / 2;
    }
  }

  function resize(): { w: number; h: number } {
    const w = canvas.clientWidth;
    const h = canvas.clientHeight;
    if (w === 0 || h === 0) return { w, h };
    if (
      canvas.width !== Math.floor(w * renderer.getPixelRatio()) ||
      canvas.height !== Math.floor(h * renderer.getPixelRatio())
    ) {
      renderer.setSize(w, h, false);
    }
    return { w, h };
  }

  function loop() {
    if (disposed) return;
    const { w, h } = resize();
    controls.update();
    if (w > 0 && h > 0) {
      const sideBySide = split && !!lapB;
      const views = sideBySide
        ? [
            { stage: stages[0]!, x: 0, width: Math.floor(w / 2) - 1 },
            { stage: stages[1]!, x: Math.floor(w / 2) + 1, width: w - Math.floor(w / 2) - 1 },
          ]
        : [{ stage: stages[0]!, x: 0, width: w }];
      renderer.setScissorTest(true);
      renderer.setClearColor('#0d0f10');
      renderer.setViewport(0, 0, w, h);
      renderer.setScissor(0, 0, w, h);
      renderer.clear();
      for (const v of views) {
        camera.aspect = v.width / h;
        camera.updateProjectionMatrix();
        aimArrows(v.stage, v.width, h);
        for (const m of lineMaterials) m.resolution.set(v.width, h);
        renderer.setViewport(v.x, 0, v.width, h);
        renderer.setScissor(v.x, 0, v.width, h);
        renderer.render(v.stage.scene, camera);
      }
      renderer.setScissorTest(false);
    }
    raf = requestAnimationFrame(loop);
  }
  loop();

  return {
    setLaps(a, b) {
      lapA = a;
      lapB = b;
      const area = extentOf(a);
      span = area.span;
      // The wall follows the size of the track on the map, not the lap's "distance" (the game counts
      // about 5,950 for a lap of any circuit): 3% of the larger side, so a short track is not dwarfed.
      // The owner found the walls right on a large track and far too tall on a short one (2026-11-27).
      height = Math.max(3, Math.min(60, area.span * 0.03));
      rebuild();
      // Another track: look at it. The same track: keep the camera where the player left it.
      if (!framed || Math.hypot(area.x - framed.x, area.z - framed.z) > 200) {
        frameCamera();
        framed = area;
      }
    },
    setChannels(ids) {
      channels = [...ids];
      for (const stage of stages) buildCurtains(stage);
    },
    setLimits(next) {
      const changed = channels.filter((id) => limits[id] !== next[id]);
      limits = { ...next };
      if (changed.length > 0) for (const stage of stages) buildCurtains(stage);
    },
    setHits(on) {
      if (on === showHits) return;
      showHits = on;
      for (const stage of stages) buildHits(stage);
    },
    setSplit(on) {
      if (on === split) return;
      split = on;
      rebuild();
    },
    setCursor(c) {
      cursor = c;
      placeCursor();
    },
    destroy() {
      disposed = true;
      cancelAnimationFrame(raf);
      controls.dispose();
      for (const stage of stages) {
        clear(stage.track);
        clear(stage.curtain);
        clear(stage.cursor);
        clear(stage.hits);
      }
      for (const t of [hitTexture.main, hitTexture.other]) t.dispose();
      renderer.dispose();
    },
  };
}

/** Centre and larger side of a lap on the map (m). */
function extentOf(lap: Lap): { x: number; z: number; span: number } {
  const xs = lap.col('x');
  const zs = lap.col('z');
  let minX = Infinity;
  let maxX = -Infinity;
  let minZ = Infinity;
  let maxZ = -Infinity;
  for (let i = 0; i < lap.length; i++) {
    minX = Math.min(minX, xs[i]!);
    maxX = Math.max(maxX, xs[i]!);
    minZ = Math.min(minZ, zs[i]!);
    maxZ = Math.max(maxZ, zs[i]!);
  }
  return { x: (minX + maxX) / 2, z: (minZ + maxZ) / 2, span: Math.max(maxX - minX, maxZ - minZ) };
}

/** Triangle indices for a ladder of n rungs (two vertices per rung). */
function ladder(n: number): number[] {
  const index: number[] = [];
  for (let i = 0; i < n - 1; i++) {
    const a = i * 2;
    index.push(a, a + 1, a + 2, a + 1, a + 3, a + 2);
  }
  return index;
}

function maxOf(values: Float32Array): number {
  let max = 0;
  for (const v of values) if (v > max) max = v;
  return max;
}

function lighter(c: Rgb, amount = 0.35): Rgb {
  return [c[0] + (1 - c[0]) * amount, c[1] + (1 - c[1]) * amount, c[2] + (1 - c[2]) * amount];
}

/** Nearest row of a lap at a distance (binary search over its distance column). */
export function nearestIndex(lap: Lap): (d: number) => number {
  const ds = lap.col('d');
  return (d) => {
    let lo = 0;
    let hi = lap.length - 1;
    while (hi - lo > 1) {
      const mid = (lo + hi) >> 1;
      if (ds[mid]! <= d) lo = mid;
      else hi = mid;
    }
    return d - ds[lo]! < ds[hi]! - d ? lo : hi;
  };
}

function label(text: string, color: string): THREE.Sprite {
  const c = document.createElement('canvas');
  c.width = 256;
  c.height = 96;
  const g = c.getContext('2d')!;
  g.fillStyle = 'rgba(14,16,18,0.85)';
  g.fillRect(0, 0, 256, 96);
  g.strokeStyle = color;
  g.lineWidth = 4;
  g.strokeRect(2, 2, 252, 92);
  g.fillStyle = color;
  g.font = 'bold 56px "Segoe UI", sans-serif';
  g.textAlign = 'center';
  g.textBaseline = 'middle';
  g.fillText(text, 128, 50);
  const texture = new THREE.CanvasTexture(c);
  texture.colorSpace = THREE.SRGBColorSpace;
  const sprite = new THREE.Sprite(new THREE.SpriteMaterial({ map: texture, depthTest: false }));
  sprite.scale.set(16, 6, 1);
  return sprite;
}

/** A car seen from above, as an arrow pointing up (the sprite turns it). */
function arrowPicture(color: string): THREE.CanvasTexture {
  const c = document.createElement('canvas');
  c.width = c.height = 128;
  const g = c.getContext('2d')!;
  g.beginPath();
  g.moveTo(64, 8);
  g.lineTo(112, 116);
  g.lineTo(64, 90);
  g.lineTo(16, 116);
  g.closePath();
  g.lineJoin = 'round';
  g.lineWidth = 10;
  g.strokeStyle = 'rgba(8,10,12,0.9)';
  g.stroke();
  g.fillStyle = color;
  g.fill();
  const texture = new THREE.CanvasTexture(c);
  texture.colorSpace = THREE.SRGBColorSpace;
  return texture;
}

/** The lap's letter in a square tag, above its car. */
function letterPicture(text: string, color: string): THREE.CanvasTexture {
  const c = document.createElement('canvas');
  c.width = c.height = 96;
  const g = c.getContext('2d')!;
  g.fillStyle = 'rgba(14,16,18,0.92)';
  g.fillRect(8, 8, 80, 80);
  g.strokeStyle = color;
  g.lineWidth = 6;
  g.strokeRect(8, 8, 80, 80);
  g.fillStyle = color;
  g.font = 'bold 58px "Bahnschrift SemiBold", "Segoe UI", sans-serif';
  g.textAlign = 'center';
  g.textBaseline = 'middle';
  g.fillText(text, 48, 52);
  const texture = new THREE.CanvasTexture(c);
  texture.colorSpace = THREE.SRGBColorSpace;
  return texture;
}

/** The orange of a wall hit, on the map and the timeline. */
export const HIT_COLOR = '#ff7a1a';

/** A burst, as in a comic's crash: solid, or an outline for the other lap. */
function hitPicture(solid: boolean): THREE.CanvasTexture {
  const c = document.createElement('canvas');
  c.width = c.height = 128;
  const g = c.getContext('2d')!;
  const points = 11;
  g.beginPath();
  for (let k = 0; k < points * 2; k++) {
    const r = k % 2 === 0 ? 58 : 30 + (k % 4 === 1 ? 4 : 0);
    const a = (k / (points * 2)) * Math.PI * 2 - Math.PI / 2;
    const x = 64 + Math.cos(a) * r;
    const y = 64 + Math.sin(a) * r;
    if (k === 0) g.moveTo(x, y);
    else g.lineTo(x, y);
  }
  g.closePath();
  g.lineJoin = 'round';
  g.lineWidth = 9;
  g.strokeStyle = 'rgba(8,10,12,0.9)';
  g.stroke();
  if (solid) {
    g.fillStyle = HIT_COLOR;
    g.fill();
    // A pale core, so it reads as a flash and not as a flower.
    g.beginPath();
    g.arc(64, 64, 15, 0, Math.PI * 2);
    g.fillStyle = '#ffe2a8';
    g.fill();
  } else {
    g.fillStyle = 'rgba(14,16,18,0.75)';
    g.fill();
    g.lineWidth = 5;
    g.strokeStyle = HIT_COLOR;
    g.stroke();
  }
  const texture = new THREE.CanvasTexture(c);
  texture.colorSpace = THREE.SRGBColorSpace;
  return texture;
}

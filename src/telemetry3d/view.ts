import * as THREE from 'three';
import { MapControls } from 'three/examples/jsm/controls/MapControls.js';
import { channel, type ChannelId } from './channels';
import type { Lap } from './lap';

/**
 * 3D telemetry over the track (ADR-0025): the road comes from the driven line of lap A, and a
 * "curtain" stands along its edge. The curtain's height is the chosen channel (pedals, balance,
 * rpm…) and its colour says what the value means. Lap A is filled and outlined in blue; lap B,
 * when given, is outlined in orange, matched to lap A by the share of the lap run.
 *
 * Coordinates as in src/tracks/scene3d.ts: game x → X, game y → Y, game z → −Z.
 */

export const LAP_A_COLOR = '#4aa3ff';
export const LAP_B_COLOR = '#ff9a3d';
const ROAD_HALF_WIDTH = 6;

export interface Telemetry3D {
  setLaps(a: Lap, b?: Lap): void;
  setChannel(id: ChannelId): void;
  /** Marks a point of lap A (0–1 of the lap), or hides the mark. */
  setCursor(share: number | null): void;
  destroy(): void;
}

interface Frame {
  /** Point on the driven line, and the curtain's foot on the road edge. */
  p: THREE.Vector3;
  foot: THREE.Vector3;
  left: THREE.Vector3;
}

export function mountTelemetry3D(canvas: HTMLCanvasElement): Telemetry3D {
  const renderer = new THREE.WebGLRenderer({ canvas, antialias: true, alpha: false });
  renderer.setPixelRatio(Math.min(2, window.devicePixelRatio));
  renderer.outputColorSpace = THREE.SRGBColorSpace;

  const scene = new THREE.Scene();
  scene.background = new THREE.Color('#15171a');
  scene.fog = new THREE.Fog('#15171a', 800, 4000);
  scene.add(new THREE.HemisphereLight('#dfe8f0', '#30343a', 1.4));
  const sun = new THREE.DirectionalLight('#ffffff', 1.2);
  sun.position.set(300, 600, 200);
  scene.add(sun);

  const camera = new THREE.PerspectiveCamera(45, 1, 1, 20000);
  const controls = new MapControls(camera, canvas);
  controls.enableDamping = true;
  controls.dampingFactor = 0.12;
  controls.maxPolarAngle = Math.PI * 0.48;

  const track = new THREE.Group();
  const curtain = new THREE.Group();
  scene.add(track, curtain);
  const cursor = new THREE.Group();
  cursor.visible = false;
  scene.add(cursor);

  let lapA: Lap | undefined;
  let lapB: Lap | undefined;
  let frames: Frame[] = [];
  let height = 12;
  let current: ChannelId = 'pedals';
  let raf = 0;
  let disposed = false;

  function clear(group: THREE.Group) {
    for (const child of [...group.children]) {
      group.remove(child);
      child.traverse((o) => {
        const mesh = o as THREE.Mesh;
        mesh.geometry?.dispose();
        const material = mesh.material as THREE.Material | THREE.Material[] | undefined;
        if (Array.isArray(material)) material.forEach((m) => m.dispose());
        else material?.dispose();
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
  function strip(inner: number, outer: number, lift: number, color: string): THREE.Mesh {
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

  function edgeLine(offset: number, color: string): THREE.Line {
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

  function buildTrack() {
    clear(track);
    if (!lapA) return;
    const all = buildFrames(lapA);
    // A circuit ends where it starts: close the road so no gap shows at the line.
    const closed = all[0]!.p.distanceTo(all[all.length - 1]!.p) < 30;
    frames = closed ? [...all, all[0]!] : all;
    track.add(strip(-28, 28, -0.4, '#1e2622'));
    track.add(strip(-ROAD_HALF_WIDTH, ROAD_HALF_WIDTH, 0, '#33363a'));
    track.add(edgeLine(ROAD_HALF_WIDTH, '#8a8f94'), edgeLine(-ROAD_HALF_WIDTH, '#8a8f94'));
    frames = all;

    // The driven line of each lap, flat on the road.
    track.add(drivenLine(lapA, LAP_A_COLOR));
    if (lapB) track.add(drivenLine(lapB, LAP_B_COLOR));

    const start = frames[0]!;
    const flag = label('S/F', '#caff02');
    flag.position.copy(start.foot).add(new THREE.Vector3(0, height + 4, 0));
    track.add(flag);
    const pole = new THREE.Line(
      new THREE.BufferGeometry().setFromPoints([
        start.foot,
        start.foot.clone().add(new THREE.Vector3(0, height + 2, 0)),
      ]),
      new THREE.LineBasicMaterial({ color: '#caff02' }),
    );
    track.add(pole);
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

  function buildCurtain() {
    clear(curtain);
    if (!lapA) return;
    const def = channel(current);
    const maxSpeed = Math.max(maxOf(lapA.col('speed')), lapB ? maxOf(lapB.col('speed')) : 0, 1);
    const scale = { maxSpeed };

    const positions: number[] = [];
    const colors: number[] = [];
    const topA: THREE.Vector3[] = [];
    frames.forEach((f, i) => {
      const r = def.read(lapA!, i, scale);
      const top = f.foot.clone().add(new THREE.Vector3(0, r.h * height, 0));
      topA.push(top);
      positions.push(f.foot.x, f.foot.y, f.foot.z, top.x, top.y, top.z);
      colors.push(
        r.color[0],
        r.color[1],
        r.color[2],
        0.3,
        r.color[0],
        r.color[1],
        r.color[2],
        0.85,
      );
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
    curtain.add(fill);
    curtain.add(outline(topA, LAP_A_COLOR));

    if (lapB) {
      // Lap B by the share of the lap run, so two lines of the same route line up.
      const ds = lapA.col('d');
      const totalA = ds[lapA.length - 1] || 1;
      const totalB = lapB.col('d')[lapB.length - 1] || 1;
      const b = lapB;
      const index = nearestIndex(b);
      const topB = frames.map((f, i) => {
        const j = index((ds[i]! / totalA) * totalB);
        const r = def.read(b, j, scale);
        return f.foot.clone().add(new THREE.Vector3(0, r.h * height, 0));
      });
      curtain.add(outline(topB, LAP_B_COLOR));
    }
  }

  function outline(points: THREE.Vector3[], color: string): THREE.Line {
    return new THREE.Line(
      new THREE.BufferGeometry().setFromPoints(points),
      new THREE.LineBasicMaterial({ color, linewidth: 2 }),
    );
  }

  function frameCamera() {
    const box = new THREE.Box3().setFromPoints(frames.map((f) => f.p));
    const center = box.getCenter(new THREE.Vector3());
    const size = box.getSize(new THREE.Vector3());
    const span = Math.max(size.x, size.z, 100);
    camera.position.set(center.x + span * 0.1, center.y + span * 0.38, center.z + span * 0.8);
    controls.target.copy(center);
    controls.update();
  }

  function buildCursor() {
    clear(cursor);
    const mat = new THREE.LineBasicMaterial({ color: '#ffffff' });
    cursor.add(
      new THREE.Line(
        new THREE.BufferGeometry().setFromPoints([
          new THREE.Vector3(0, 0, 0),
          new THREE.Vector3(0, height * 1.15, 0),
        ]),
        mat,
      ),
    );
    const dot = new THREE.Mesh(
      new THREE.SphereGeometry(1.4, 16, 12),
      new THREE.MeshBasicMaterial({ color: '#ffffff' }),
    );
    cursor.add(dot);
  }

  function resize() {
    const w = canvas.clientWidth;
    const h = canvas.clientHeight;
    if (w === 0 || h === 0) return;
    if (
      canvas.width !== Math.floor(w * renderer.getPixelRatio()) ||
      canvas.height !== Math.floor(h * renderer.getPixelRatio())
    ) {
      renderer.setSize(w, h, false);
      camera.aspect = w / h;
      camera.updateProjectionMatrix();
    }
  }

  function loop() {
    if (disposed) return;
    resize();
    controls.update();
    renderer.render(scene, camera);
    raf = requestAnimationFrame(loop);
  }
  loop();

  return {
    setLaps(a, b) {
      const first = !lapA;
      lapA = a;
      lapB = b;
      const total = a.col('d')[a.length - 1] ?? 0;
      // Tall enough to read from the whole-lap view, as in a sim's telemetry wall.
      height = Math.max(20, Math.min(80, total / 25));
      buildTrack();
      buildCurtain();
      buildCursor();
      if (first) frameCamera();
    },
    setChannel(id) {
      current = id;
      buildCurtain();
    },
    setCursor(share) {
      if (share === null || !lapA || frames.length === 0) {
        cursor.visible = false;
        return;
      }
      const total = lapA.col('d')[lapA.length - 1] ?? 0;
      const d = share * total;
      const i = Math.min(frames.length - 1, nearestIndex(lapA)(d));
      cursor.position.copy(frames[i]!.foot);
      cursor.visible = true;
    },
    destroy() {
      disposed = true;
      cancelAnimationFrame(raf);
      controls.dispose();
      clear(track);
      clear(curtain);
      clear(cursor);
      renderer.dispose();
    },
  };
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

/** Nearest row of a lap at a distance (binary search over its distance column). */
function nearestIndex(lap: Lap): (d: number) => number {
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

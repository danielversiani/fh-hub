using System;
using System.Collections.Generic;
using System.Linq;
using ForzaPaddock.Core.Speedo.Light;

namespace ForzaPaddock.App.Speedo.Light
{
    /// <summary>The three pictures a model is made of, from the back to the front; in 3D each has a depth of its own.</summary>
    internal enum LightLayer { Back, Light, Front }

    /// <summary>One thing the player picks in a model: the piece of a field, or an option of the drawing.</summary>
    internal sealed class LightChoice
    {
        private readonly (string value, string pt, string en)[]? _values;
        private readonly string _pt, _en;

        /// <summary>A field that takes any piece.</summary>
        public LightChoice(string key, string pt, string en, string own)
        {
            Key = key;
            _pt = pt;
            _en = en;
            Own = own;
        }

        /// <summary>An option with its own values, as (value, Portuguese, English).</summary>
        public LightChoice(string key, string pt, string en, string own, params (string value, string pt, string en)[] values) : this(key, pt, en, own)
        {
            _values = values;
        }

        public string Key { get; }
        public string Own { get; }
        public bool IsField => _values == null;
        public string Name => Kit.Say(_pt, _en);

        /// <summary>The values with the names to show.</summary>
        public IEnumerable<(string value, string name)> Values =>
            _values != null ? _values.Select(v => (v.value, Kit.Say(v.pt, v.en))) : LightPiece.All.Select(p => (p.Id, p.Name));

        public bool Has(string value) => _values != null ? _values.Any(v => v.value == value) : LightPiece.Of(value) != null;
    }

    /// <summary>
    /// A speedometer made of light (2026-12-20, from the owner's round of pictures): its size in units of its own, its
    /// colours and choices, and the drawing of its three layers. One object per model, used by one thread: what it keeps
    /// between pictures must be kept by a key with everything it depends on, since two boxes may draw it in turn.
    /// </summary>
    internal abstract class LightModel
    {
        private static Dictionary<int, LightModel>? _all;

        /// <summary>The owner's number, which stays (he talks of them by number), and what the settings keep.</summary>
        public abstract int Id { get; }
        public abstract string Name { get; }
        public abstract double W { get; }
        public abstract double H { get; }
        /// <summary>Where it goes on the screen: its centre and width, in shares of the screen.</summary>
        public abstract (double x, double y, double w) Place { get; }
        /// <summary>1 for a model by the side of the screen, 0 for one in the middle.</summary>
        public virtual double Yaw => 0;
        /// <summary>How much the light layer and the front one glow.</summary>
        public virtual (double light, double front) Bloom => (1, .35);
        public abstract string C1 { get; }
        public abstract string C2 { get; }
        public virtual string Hot => "#ff3b3b";
        public virtual string Ink => "#ffffff";
        public virtual LightChoice[] Choices => new LightChoice[0];

        public abstract void Draw(LightLayer layer, Ctx c, LightState t, LightInk o);

        /// <summary>The models the app has, by number.</summary>
        public static IReadOnlyDictionary<int, LightModel> All => _all ??= Find<LightModel>().ToDictionary(m => m.Id);
        /// <remarks>Only where Skia is ready (<see cref="SkiaHost.Ready"/>): there are none without it.</remarks>
        public static LightModel Of(int id) => All.TryGetValue(id, out var m) ? m : All[All.Keys.Min()];

        /// <summary>
        /// The models and pieces make Skia objects as they are made: Skia's own file must be loaded first, by its full path,
        /// or Windows may hand over another program's older copy, which fails. Without it there are none.
        /// </summary>
        internal static IEnumerable<T> Find<T>() => !SkiaHost.Ready ? Enumerable.Empty<T>() : typeof(LightModel).Assembly.GetTypes()
            .Where(t => !t.IsAbstract && typeof(T).IsAssignableFrom(t)).Select(t => (T)Activator.CreateInstance(t, true));
    }

    /// <summary>A small instrument that goes in any model's field, drawn to the box it is given.</summary>
    internal abstract class LightPiece
    {
        private static List<LightPiece>? _all;

        public abstract string Id { get; }
        public abstract string Name { get; }
        /// <summary>The order in the lists.</summary>
        public virtual int Order => 50;

        /// <param name="key">Tells this box from another that shows the same piece, for the pictures kept.</param>
        public abstract void Draw(Ctx c, double w, double h, LightState t, LightInk o, string key);

        public static IReadOnlyList<LightPiece> All => _all ??= LightModel.Find<LightPiece>().OrderBy(p => p.Order).ToList();
        public static LightPiece? Of(string id) => All.FirstOrDefault(p => p.Id == id);
    }

    /// <summary>An empty field.</summary>
    internal sealed class NothingPiece : LightPiece
    {
        public override string Id => "vazio";
        public override string Name => Kit.Say("Nada", "Nothing");
        public override int Order => 99;

        public override void Draw(Ctx c, double w, double h, LightState t, LightInk o, string key)
        {
        }
    }
}

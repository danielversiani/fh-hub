using System;
using System.Collections.Generic;

namespace ForzaPaddock.Core.Speedo
{
    /// <summary>
    /// A few pictures kept by what they show (a key), the one used longest ago dropped first. Each speedometer keeps its
    /// Painel's still parts on its own shelf (2026-12-13, more than one speedometer): on one shared shelf, two boxes
    /// drawn in turn at two sizes, each on the screen and for OBS, would push each other's pictures out and every frame
    /// would draw them again (37 ms at half of a 3440-wide screen). Dropping only the oldest, not all of them, is what
    /// the boxes' kept pictures learned on 2026-12-11. Not thread-safe: the painter locks around it.
    /// </summary>
    public sealed class KeptLayers<T> where T : class, IDisposable
    {
        private readonly int _capacity;
        // Newest first.
        private readonly LinkedList<KeyValuePair<string, T>> _order = new LinkedList<KeyValuePair<string, T>>();
        private readonly Dictionary<string, LinkedListNode<KeyValuePair<string, T>>> _byKey =
            new Dictionary<string, LinkedListNode<KeyValuePair<string, T>>>(StringComparer.Ordinal);

        public KeptLayers(int capacity)
        {
            if (capacity < 1) throw new ArgumentOutOfRangeException(nameof(capacity));
            _capacity = capacity;
        }

        /// <summary>How many pictures are kept now.</summary>
        public int Count => _byKey.Count;

        /// <summary>How many pictures were made since the shelf was made (for the tests and the previews).</summary>
        public int Made { get; private set; }

        /// <summary>
        /// The picture kept for a key, made by <paramref name="make"/> the first time. Past the capacity, the picture used
        /// longest ago is disposed and dropped (never the one returned).
        /// </summary>
        public T Get(string key, Func<T> make)
        {
            if (_byKey.TryGetValue(key, out var node))
            {
                if (node != _order.First)
                {
                    _order.Remove(node);
                    _order.AddFirst(node);
                }
                return node.Value.Value;
            }
            var value = make();
            Made++;
            _byKey[key] = _order.AddFirst(new KeyValuePair<string, T>(key, value));
            while (_byKey.Count > _capacity)
            {
                var oldest = _order.Last!;
                _order.RemoveLast();
                _byKey.Remove(oldest.Value.Key);
                oldest.Value.Value.Dispose();
            }
            return value;
        }

        /// <summary>Disposes and drops every picture.</summary>
        public void Clear()
        {
            foreach (var pair in _order) pair.Value.Dispose();
            _order.Clear();
            _byKey.Clear();
        }
    }
}

using System;
using System.Collections.Generic;
using System.Linq;
using InkFlow.Models;

namespace InkFlow.Core
{
    public sealed class Document
    {
        private sealed class Change
        {
            public List<KeyValuePair<int, Annotation>> Removed;
            public List<KeyValuePair<int, Annotation>> Added;
            public long Before, After;
            public List<DrawingLayer> LayersBefore, LayersAfter;
            public int Weight => Removed.Concat(Added).Sum(p => p.Value.Points.Count + 1);
        }
        private readonly List<Annotation> items = new List<Annotation>();
        private readonly List<DrawingLayer> layers = new List<DrawingLayer> { new DrawingLayer { Id = 0 } };
        private readonly List<Change> undo = new List<Change>();
        private readonly Stack<Change> redo = new Stack<Change>();
        private long revision, nextRevision, savedRevision;
        public IReadOnlyList<Annotation> Items => items;
        public IReadOnlyList<DrawingLayer> Layers => layers;
        public IEnumerable<Annotation> VisibleItems => layers.Where(l => l.Visible).SelectMany(l => items.Where(a => a.LayerId == l.Id));
        public bool CanUndo => undo.Count > 0;
        public bool CanRedo => redo.Count > 0;
        public bool Dirty => revision != savedRevision;
        public event Action Changed;
        public void MarkSaved() { savedRevision = revision; Changed?.Invoke(); }
        public void Add(Annotation item) => Edit(new Annotation[0], new[] { item });
        public void AddRange(IEnumerable<Annotation> added) => Edit(new Annotation[0], added);
        public void Remove(IEnumerable<Annotation> removed) => Edit(removed, new Annotation[0]);
        public bool Replace(Annotation before, Annotation after)
        {
            int index = items.IndexOf(before);
            if (index < 0) return false;
            Commit(new Change { Removed = new List<KeyValuePair<int, Annotation>> { Pair(index, before) }, Added = new List<KeyValuePair<int, Annotation>> { Pair(index, after) } });
            return true;
        }
        public void Clear() => Remove(items.ToArray());
        public void Load(IEnumerable<Annotation> loaded, IEnumerable<DrawingLayer> loadedLayers = null)
        {
            var nextItems = loaded.ToList();
            var nextLayers = loadedLayers?.Select(l => l.Clone()).ToList() ?? new List<DrawingLayer> { new DrawingLayer { Id = 0 } };
            Storage.Validate(new Session { Annotations = nextItems, Layers = nextLayers });
            items.Clear(); items.AddRange(nextItems); undo.Clear(); redo.Clear();
            layers.Clear(); layers.AddRange(nextLayers);
            revision = ++nextRevision; savedRevision = revision; Changed?.Invoke();
        }
        public void ReplaceMany(IDictionary<Annotation, List<Annotation>> replacements)
        {
            int offset = 0;
            var change = new Change { Removed = new List<KeyValuePair<int, Annotation>>(), Added = new List<KeyValuePair<int, Annotation>>() };
            for (int i = 0; i < items.Count; i++)
            {
                List<Annotation> parts;
                if (!replacements.TryGetValue(items[i], out parts)) continue;
                change.Removed.Add(Pair(i, items[i]));
                for (int j = 0; j < parts.Count; j++) change.Added.Add(Pair(i + offset + j, parts[j]));
                offset += parts.Count - 1;
            }
            if (change.Removed.Count > 0) Commit(change);
        }
        public void SetLayers(IEnumerable<DrawingLayer> updated)
        {
            var next = updated.Select(l => l.Clone()).ToList();
            Storage.ValidateLayers(next);
            var ids = new HashSet<int>(next.Select(l => l.Id));
            Commit(new Change
            {
                LayersBefore = layers.Select(l => l.Clone()).ToList(), LayersAfter = next,
                Removed = items.Select((a, i) => Pair(i, a)).Where(p => !ids.Contains(p.Value.LayerId)).ToList(),
                Added = new List<KeyValuePair<int, Annotation>>()
            });
        }
        private static KeyValuePair<int, Annotation> Pair(int i, Annotation a) => new KeyValuePair<int, Annotation>(i, a);
        private void Edit(IEnumerable<Annotation> removed, IEnumerable<Annotation> added)
        {
            var remove = removed.Distinct().Where(items.Contains).Select(a => Pair(items.IndexOf(a), a)).OrderBy(p => p.Key).ToList();
            var add = added.Select((a, i) => Pair(items.Count - remove.Count + i, a)).ToList();
            if (remove.Count + add.Count > 0) Commit(new Change { Removed = remove, Added = add });
        }
        private void Commit(Change change)
        {
            change.Before = revision; change.After = ++nextRevision;
            Apply(change.Removed, change.Added); revision = change.After;
            ApplyLayers(change.LayersAfter);
            undo.Add(change); redo.Clear();
            while (undo.Count > 120 || (undo.Count > 1 && undo.Sum(c => (long)c.Weight) > 500000)) undo.RemoveAt(0);
            Changed?.Invoke();
        }
        private void ApplyLayers(List<DrawingLayer> updated) { if (updated != null) { layers.Clear(); layers.AddRange(updated.Select(l => l.Clone())); } }
        private void Apply(List<KeyValuePair<int, Annotation>> remove, List<KeyValuePair<int, Annotation>> add)
        {
            foreach (var p in remove.OrderByDescending(p => p.Key)) items.RemoveAt(p.Key);
            foreach (var p in add.OrderBy(p => p.Key)) items.Insert(p.Key, p.Value);
        }
        public void Undo()
        {
            if (!CanUndo) return;
            var change = undo[undo.Count - 1]; undo.RemoveAt(undo.Count - 1);
            Apply(change.Added, change.Removed); ApplyLayers(change.LayersBefore); revision = change.Before; redo.Push(change); Changed?.Invoke();
        }
        public void Redo()
        {
            if (!CanRedo) return;
            var change = redo.Pop(); Apply(change.Removed, change.Added); ApplyLayers(change.LayersAfter); revision = change.After; undo.Add(change); Changed?.Invoke();
        }
    }
}

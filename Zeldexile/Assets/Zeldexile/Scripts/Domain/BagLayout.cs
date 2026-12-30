using System.Collections.Generic;

namespace Zeldexile.Domain
{
    /// <summary>The arrows of the bag: one cell for all of them, and the hero knows how many.</summary>
    public sealed class ArrowPile
    {
        public static readonly ArrowPile One = new ArrowPile();
        private ArrowPile() { }
    }

    /// <summary>
    /// Which cell of the bag each thing is in. Things stay where the player left them, with holes between them; only what
    /// has just come into the bag looks for a place by itself, the first empty cell.
    /// </summary>
    public sealed class BagLayout
    {
        /// <summary>
        /// The room of the bag: five rows of ten. A journey from when it had no end may bring more: what is over the limit stays
        /// after the last cell until the player lets go of something, and nothing else comes in.
        /// </summary>
        public const int Columns = 10, Rows = 5, Size = Columns * Rows;

        private readonly List<object> _cells = new List<object>();
        private readonly HashSet<object> _known = new HashSet<object>();

        /// <summary>One entry for each cell, null for an empty one; it ends at the last thing.</summary>
        public IReadOnlyList<object> Cells => _cells;

        public int IndexOf(object item) => item == null ? -1 : _cells.IndexOf(item);

        public void Clear() => _cells.Clear();

        /// <summary>Brings a thing back to the cell it was saved in. Without one, or with it taken, <see cref="Sync"/> finds it a place.</summary>
        public void Place(object item, int cell)
        {
            if (item == null || cell < 0 || cell >= Size || IndexOf(item) >= 0) return;
            while (_cells.Count <= cell) _cells.Add(null);
            if (_cells[cell] == null) _cells[cell] = item;
        }

        /// <summary>Moves a thing to a cell. Whatever was there goes to the cell this one leaves.</summary>
        public bool Move(object item, int cell)
        {
            var from = IndexOf(item);
            if (from < 0 || cell < 0 || cell >= Size) return false;
            while (_cells.Count <= cell) _cells.Add(null);
            (_cells[from], _cells[cell]) = (_cells[cell], _cells[from]);
            Trim();
            return true;
        }

        /// <summary>
        /// Forgets what left the bag and finds a cell for what came in. <paramref name="vacated"/> is the cell of the thing
        /// just equipped: the one it replaced takes that cell.
        /// </summary>
        public void Sync(IReadOnlyList<object> carried, int vacated = -1)
        {
            _known.Clear();
            for (var i = 0; i < carried.Count; i++) _known.Add(carried[i]);
            // What stays in the set after this has no cell yet.
            for (var i = 0; i < _cells.Count; i++)
                if (_cells[i] != null && !_known.Remove(_cells[i])) _cells[i] = null;

            for (var i = 0; i < carried.Count && _known.Count > 0; i++)
            {
                if (!_known.Remove(carried[i])) continue;
                var cell = vacated >= 0 && vacated < _cells.Count && _cells[vacated] == null ? vacated : _cells.IndexOf(null);
                vacated = -1;
                if (cell < 0) _cells.Add(carried[i]);
                else _cells[cell] = carried[i];
            }

            Trim();
        }

        private void Trim()
        {
            var end = _cells.Count;
            while (end > 0 && _cells[end - 1] == null) end--;
            _cells.RemoveRange(end, _cells.Count - end);
        }
    }
}

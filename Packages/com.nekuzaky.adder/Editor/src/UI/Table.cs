using System.Collections.Generic;
using UnityEngine.UIElements;

namespace Nekuzaky.Adder.Editor
{
    /// <summary>
    /// A titled table whose rows are reused from one refresh to the next, so live views do not rebuild their
    /// elements ten times a second.
    /// </summary>
    internal sealed class Table
    {
        #region Public

        public VisualElement Root { get; }

        #endregion


        #region Private and Protected

        private readonly (string header, float width)[] _columns;
        private readonly VisualElement _rows;
        private readonly Label _empty;
        private readonly List<TableRow> _pool = new();

        #endregion


        #region Main API

        /// <param name="columns">Header and width of every column; a negative width grows to fill.</param>
        public Table(string glyph, string title, params (string header, float width)[] columns)
        {
            _columns = columns;
            Root = Ui.Box("ad-column");
            Root.Add(Ui.GroupTitle(glyph, title));

            var table = Ui.Box("ad-table");
            var header = Ui.Box("ad-table-header");
            foreach (var (text, width) in columns) header.Add(Cell(text, width));
            table.Add(header);

            var scroll = new ScrollView { style = { maxHeight = 520f } };
            _rows = scroll.contentContainer;
            table.Add(scroll);
            _empty = Ui.Help(string.Empty);
            _empty.style.marginLeft = 8f;
            _empty.style.marginTop = 6f;
            table.Add(_empty);
            Root.Add(table);
        }

        /// <summary>Shows <paramref name="count"/> rows, or <paramref name="emptyText"/> when there are none.</summary>
        public void Resize(int count, string emptyText)
        {
            while (_pool.Count < count) _pool.Add(new TableRow(this));
            for (var i = 0; i < _pool.Count; i++)
            {
                var visible = i < count;
                if (visible && _pool[i].Root.parent == null) _rows.Add(_pool[i].Root);
                Ui.Show(_pool[i].Root, visible);
            }
            _empty.text = emptyText;
            Ui.Show(_empty, count == 0);
        }

        public TableRow Row(int index) => _pool[index];

        #endregion


        #region Tools and Utilities

        private static Label Cell(string text, float width)
        {
            var cell = Ui.Styled(text, "ad-cell");
            if (width < 0f) cell.AddToClassList("ad-cell--grow");
            else cell.style.width = width;
            return cell;
        }

        internal sealed class TableRow
        {
            public VisualElement Root { get; }
            private readonly Label[] _cells;

            public TableRow(Table table)
            {
                Root = Ui.Box("ad-table-row");
                _cells = new Label[table._columns.Length];
                for (var i = 0; i < _cells.Length; i++)
                {
                    _cells[i] = Cell(string.Empty, table._columns[i].width);
                    Root.Add(_cells[i]);
                }
            }

            public void Set(int column, string text, string tone, string tooltip = null)
            {
                var cell = _cells[column];
                if (cell.text != text) cell.text = text;
                cell.tooltip = tooltip;
                if ((string)cell.userData == tone) return;
                if (cell.userData is string previous) cell.RemoveFromClassList(previous);
                if (!string.IsNullOrEmpty(tone)) cell.AddToClassList(tone);
                cell.userData = tone;
            }
        }

        #endregion
    }
}

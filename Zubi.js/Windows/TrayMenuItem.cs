using Zubi.js;

namespace Windows
{
    public sealed class TrayMenuItem : Plugin
    {
        #region Fields

        /// <summary>
        /// Hijos del submenú. Si hay elementos, este ítem actúa como submenú.
        /// </summary>
        internal readonly List<TrayMenuItem> Items = new();

        // ─── Estado interno gestionado por TrayIcon ───
        internal uint Id { get; set; }

        internal TrayMenuItem? _parent;

        #endregion

        #region Properties

        public string Text { get; set; } = string.Empty;
        public bool Enabled { get; set; } = true;
        public bool Visible { get; set; } = true;
        public bool Checked { get; set; }
        public bool Default { get; set; }
        public bool IsSeparator { get; set; }
        public int Count => Items.Count;
        public bool IsEmpty => Items.Count == 0;

        #endregion

        

        /// <summary>
        /// Se dispara cuando el usuario selecciona este ítem.
        /// </summary>
        public event EventHandler<TrayMenuItem>? Click;

        public TrayMenuItem(string text = "") 
        { 
            Text = text; 
        }

        #region Methods

        public void Add(TrayMenuItem item)
        {
            CheckItem(item);
            CheckItemParent(item);
            Items.Add(item);
            item._parent = this;
        }

        public bool Remove(TrayMenuItem item)
        {
            CheckItem(item);
            var retval = Items.Remove(item);
            
            if(retval)
                item._parent = null;

            return retval;
        }

        public void RemoveAt(int index)
        {
            CheckIndex(index);
            var item = Items[index];
            item._parent = null;
            Items.RemoveAt(index);
        }

        public void Clear()
        {
            foreach (var item in Items)
                item._parent = null;
            
            Items.Clear();
        }

        public TrayMenuItem GetItem(int index)
        {
            CheckIndex(index);
            return Items[index];
        }

        public bool Contains(TrayMenuItem item)
        {
            return Items.Contains(item);
        }

        public void SetItem(int index, TrayMenuItem item)
        {
            CheckItem(item);
            CheckItemParent(item);
            CheckIndex(index);
            Items[index] = item;
        }

        public void DisposeItems()
        {
            foreach (var item in Items)
                item.Dispose();

            Items.Clear();
        }

        public void ToggleChecked()
        {
            Checked = !Checked;
        }

        #endregion

        internal static void CheckItem(TrayMenuItem item)
        {
            if(item == null)
                throw new ArgumentNullException(nameof(item));
        }

        internal static void CheckItemParent(TrayMenuItem item)
        {
            if (item._parent != null)
                throw new InvalidOperationException("The item already belongs to a submenu");
        }

        private void CheckIndex(int index)
        {
            if (index < 0 || index >= Items.Count)
                throw new ArgumentOutOfRangeException(nameof(index));
        }

        internal void RaiseClick() => Click?.Invoke(this, this);

        protected override void Dispose(bool disposing)
        {
            _parent = null;
            DisposeItems();
        }
    }
}

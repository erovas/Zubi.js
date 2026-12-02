using System;
using System.Collections.Generic;
using System.Text;
using Zubi.js;

namespace Windows
{
    public sealed class TrayMenu : Plugin
    {
        #region Fields

        /// <summary>
        /// Hijos del submenú. Si hay elementos, este ítem actúa como submenú.
        /// </summary>
        internal readonly List<TrayMenuItem> Items = new();

        // ─── Estado interno gestionado por TrayIcon ───
        internal uint Id { get; set; }

        #endregion

        #region Properties

        public int Count => Items.Count;
        public bool IsEmpty => Items.Count == 0;

        #endregion

        internal TrayMenu()
        {
            
        }

        #region Methods

        public void Add(TrayMenuItem item)
        {
            TrayMenuItem.CheckItem(item);
            TrayMenuItem.CheckItemParent(item);
            Items.Add(item);
        }

        public bool Remove(TrayMenuItem item)
        {
            TrayMenuItem.CheckItem(item);
            return Items.Remove(item);
        }

        public void RemoveAt(int index)
        {
            CheckIndex(index);
            Items.RemoveAt(index);
        }

        public void Clear()
        {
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
            TrayMenuItem.CheckItem(item);
            TrayMenuItem.CheckItemParent(item);
            CheckIndex(index);
            Items[index] = item;
        }

        public void DisposeItems()
        {
            foreach (var item in Items)
                item.Dispose();

            Items.Clear();
        }

        public TrayMenuItem CreateItem(string text = "")
        {
            return new TrayMenuItem(text);
        }

        #endregion

        private void CheckIndex(int index)
        {
            if (index < 0 || index >= Items.Count)
                throw new ArgumentOutOfRangeException(nameof(index));
        }

        protected override void Dispose(bool disposing)
        {
            DisposeItems();
        }
    }
}

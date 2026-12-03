using System;

namespace WFAS.Mvvm
{
    // UI row with a stable caller-owned identity. Use detached data, never Revit API objects.
    public sealed class SelectableChoice<TKey> : ObservableObject
    {
        private bool selected;
        public TKey Key { get; }
        public string Label { get; }
        public bool Selected { get => selected; set => Set(ref selected, value); }

        public SelectableChoice(TKey key, string label, bool selected = false)
        {
            Key = key;
            Label = label ?? "";
            this.selected = selected;
        }

        public bool Matches(string query) =>
            string.IsNullOrWhiteSpace(query) ||
            Label.IndexOf(query.Trim(), StringComparison.CurrentCultureIgnoreCase) >= 0;
    }
}

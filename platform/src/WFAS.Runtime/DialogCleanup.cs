using System;
using System.Collections.Generic;
using System.Diagnostics;

namespace WFAS.Runtime
{
    // Single owner thread; not a concurrent subscription registry.
    public sealed class DialogCleanup : IDisposable
    {
        private readonly List<Action> actions = new List<Action>();
        private readonly Action<Exception> onError;
        private bool disposed;

        public DialogCleanup(Action<Exception> onError = null) { this.onError = onError; }

        public void Add(Action action)
        {
            if (action == null) throw new ArgumentNullException(nameof(action));
            if (disposed) throw new ObjectDisposedException(nameof(DialogCleanup));
            actions.Add(action);
        }

        public void Dispose()
        {
            if (disposed) return;
            disposed = true;
            try
            {
                for (int i = actions.Count - 1; i >= 0; i--)
                {
                    try { actions[i](); }
                    catch (Exception ex)
                    {
                        // A failing reporter must not prevent remaining cleanup.
                        try
                        {
                            if (onError != null) onError(ex);
                            else Trace.TraceWarning("WFAS dialog cleanup: " + ex.GetType().Name);
                        }
                        catch (Exception) { }
                    }
                }
            }
            finally { actions.Clear(); }
        }
    }
}

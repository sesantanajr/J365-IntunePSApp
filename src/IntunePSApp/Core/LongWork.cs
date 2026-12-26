using System;
using System.Collections.Generic;
using System.Linq;
using Microsoft.Win32.SafeHandles;

namespace J365.IntunePSApp.Core
{
    /// <summary>
    /// Work that takes a while and must not be cut in the middle: a package being generated, a batch, a publication, a
    /// download. While one runs the computer does not go to sleep by itself (an upload of several GB takes longer than the
    /// time of most power plans), and a Windows sign-out, or closing the window, asks first.
    /// </summary>
    public sealed class LongWork : IDisposable
    {
        private static readonly List<LongWork> Running = new List<LongWork>();
        private readonly string _reason;
        private readonly bool _holdsSession;
        private readonly SafeWaitHandle _request;

        /// <summary>The last work that held the session ended (on the thread that ended it).</summary>
        public static event Action Ended;

        /// <summary>What runs now, as the person started it (the batch, not the package it is generating), or null.</summary>
        public static string Current
        {
            get { lock (Running) return Running.FirstOrDefault(w => w._holdsSession)?._reason; }
        }

        internal bool KeepsAwake { get; }

        /// <param name="reason">Said to the person, and shown by "powercfg /requests".</param>
        /// <param name="holdsSession">False for work that is simply done again (a download): it keeps the computer awake, but a sign-out goes on.</param>
        public static LongWork Begin(string reason, bool holdsSession = true)
        {
            var work = new LongWork(reason, holdsSession);
            lock (Running) Running.Add(work);
            return work;
        }

        private LongWork(string reason, bool holdsSession)
        {
            _reason = reason.TrimEnd('.', '…', ' ');
            _holdsSession = holdsSession;
            // A request of its own, not SetThreadExecutionState: that one belongs to a thread, and the work changes threads.
            var context = new NativeMethods.REASON_CONTEXT { Flags = NativeMethods.POWER_REQUEST_CONTEXT_SIMPLE_STRING, Reason = AppInfo.Name + ": " + _reason };
            _request = NativeMethods.PowerCreateRequest(ref context);
            KeepsAwake = !_request.IsInvalid && NativeMethods.PowerSetRequest(_request, NativeMethods.PowerRequestSystemRequired);
        }

        public void Dispose()
        {
            bool last;
            lock (Running)
            {
                if (!Running.Remove(this)) return;
                last = _holdsSession && !Running.Any(w => w._holdsSession);
            }
            if (KeepsAwake) NativeMethods.PowerClearRequest(_request, NativeMethods.PowerRequestSystemRequired);
            _request.Dispose();
            if (last) Ended?.Invoke();
        }
    }
}

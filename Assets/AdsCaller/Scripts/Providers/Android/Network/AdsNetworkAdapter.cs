using System;
using AdPosition = AdsBannerPosition;

namespace AdsCallerAndroid
{
    public enum NetworkEvent { Loaded, LoadFailed, Opened, Closed, ShowFailed, Reward }

    /// <summary>SDK boundary. Ad policy, retries, consent and shared leases are owned by AdsCaller.</summary>
    public abstract class AdsNetworkAdapter : IDisposable
    {
        protected readonly AdsCallerConfig Config;
        protected readonly Action<Action> Dispatch;
        protected bool disposed;
        public abstract EnumsJar.AdNetworkSource Source { get; }
        public bool Initialized { get; protected set; }
        public event Action<OutAdFormat, NetworkEvent, int, string> Event;
        public event Action Ready;
        protected AdsNetworkAdapter(AdsCallerConfig config, Action<Action> dispatch) { Config = config; Dispatch = dispatch; }
        protected void Emit(OutAdFormat format, NetworkEvent stage, int request = 0, string reason = null)
        { if (!disposed) Event?.Invoke(format, stage, request, reason); }
        protected void SetReady() { if (disposed || Initialized) return; Initialized = true; Ready?.Invoke(); }
        public abstract void Initialize();
        public abstract bool CanShow(OutAdFormat format);
        public virtual bool IsLoadBlocked(OutAdFormat format) => false;
        public abstract void Load(OutAdFormat format);
        public abstract void Show(OutAdFormat format, int request);
        public abstract void SetBanner(OutAdFormat format, bool visible, AdPosition position);
        public abstract void Invalidate(OutAdFormat format);
        public virtual void QuarantineAfterTimeout(OutAdFormat format) { Invalidate(format); }
        public abstract void Dispose();
    }
}

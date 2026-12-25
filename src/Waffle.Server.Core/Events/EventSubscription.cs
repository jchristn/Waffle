namespace Waffle.Server.Core.Events
{
    using System;
    using System.Collections.Generic;
    using System.Threading;
    using System.Threading.Channels;
    using Waffle.Server.Core.Enums;

    /// <summary>
    /// The events one client receives. A client that reads too slowly loses events and is told so.
    /// </summary>
    public sealed class EventSubscription : IDisposable
    {
        private const int _Capacity = EventHub.Capacity + 1000;
        private readonly Channel<ServerEvent> _Channel = Channel.CreateBounded<ServerEvent>(new BoundedChannelOptions(_Capacity) { SingleReader = true, FullMode = BoundedChannelFullMode.Wait });
        private readonly string? _TenantId;
        private readonly RoleEnum _Role;
        private readonly Action<EventSubscription> _Remove;
        private HashSet<string> _RunIds = new HashSet<string>();
        private HashSet<string> _Types = new HashSet<string>();
        private int _Lost = 0;

        /// <summary>
        /// Events to send, in order.
        /// </summary>
        public ChannelReader<ServerEvent> Reader
        {
            get { return _Channel.Reader; }
        }

        internal EventSubscription(string? tenantId, RoleEnum role, Action<EventSubscription> remove)
        {
            _TenantId = tenantId;
            _Role = role;
            _Remove = Require.NotNull(remove, nameof(remove));
        }

        /// <summary>
        /// Whether events were lost since the last call.
        /// </summary>
        /// <returns>True once after a loss.</returns>
        public bool TakeLost()
        {
            return Interlocked.Exchange(ref _Lost, 0) == 1;
        }

        /// <inheritdoc />
        public void Dispose()
        {
            _Remove(this);
            _Channel.Writer.TryComplete();
        }

        internal void Filter(IReadOnlyCollection<string> runIds, IReadOnlyCollection<string> types)
        {
            _RunIds = new HashSet<string>(Require.NotNull(runIds, nameof(runIds)), StringComparer.Ordinal);
            _Types = new HashSet<string>(Require.NotNull(types, nameof(types)), StringComparer.Ordinal);
        }

        internal void Offer(ServerEvent item)
        {
            // System administrators come first in the enumeration, so a smaller value is a higher role.
            if (_Role > item.RequiredRole) return;
            if (item.TenantId != null && _TenantId != null && item.TenantId != _TenantId) return;
            if (_RunIds.Count > 0 && (item.RunId == null || !_RunIds.Contains(item.RunId))) return;
            if (_Types.Count > 0 && !_Types.Contains(item.Type)) return;
            if (!_Channel.Writer.TryWrite(item)) Interlocked.Exchange(ref _Lost, 1);
        }
    }
}

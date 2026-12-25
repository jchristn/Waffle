namespace Waffle.Server.Core.Events
{
    using System;
    using System.Collections.Generic;
    using System.Linq;
    using System.Text.Json;
    using Waffle.Server.Core.Enums;

    /// <summary>
    /// Sends events to subscribers inside this process and keeps the latest ones for clients that reconnect. Publishing
    /// never waits for a slow subscriber. Thread safe.
    /// </summary>
    public sealed class EventHub
    {
        /// <summary>
        /// Events kept for replay.
        /// </summary>
        public const int Capacity = 5000;

        private readonly object _Lock = new object();
        private readonly Queue<ServerEvent> _Recent = new Queue<ServerEvent>();
        private readonly List<EventSubscription> _Subscriptions = new List<EventSubscription>();
        private long _Sequence = 0;

        /// <summary>
        /// Changes at every start of the server.
        /// </summary>
        public string InstanceId { get; } = Guid.NewGuid().ToString("N");

        /// <summary>
        /// Number of the latest event.
        /// </summary>
        public long Sequence
        {
            get { lock (_Lock) return _Sequence; }
        }

        /// <summary>
        /// Number of subscribers.
        /// </summary>
        public int Subscribers
        {
            get { lock (_Lock) return _Subscriptions.Count; }
        }

        /// <summary>
        /// Publish an event.
        /// </summary>
        /// <param name="type">Event type.</param>
        /// <param name="tenantId">Tenant that may see it. Null for the server itself, which every caller may see.</param>
        /// <param name="runId">Run, or null.</param>
        /// <param name="data">Data. It is serialized at once.</param>
        /// <param name="requiredRole">Lowest role that may see it.</param>
        public void Publish<T>(string type, string? tenantId, string? runId, T data, RoleEnum requiredRole = RoleEnum.Viewer)
        {
            Require.NotBlank(type, nameof(type));
            Require.Defined(requiredRole, nameof(requiredRole));
            JsonElement json = ServerJson.ToElement(data);
            lock (_Lock)
            {
                ServerEvent item = new ServerEvent(type, ++_Sequence, tenantId, runId, json, requiredRole);
                _Recent.Enqueue(item);
                if (_Recent.Count > Capacity) _Recent.Dequeue();
                foreach (EventSubscription subscription in _Subscriptions) subscription.Offer(item);
            }
        }

        /// <summary>
        /// Subscribe to the events a caller may see.
        /// </summary>
        /// <param name="tenantId">Tenant, or null for every tenant.</param>
        /// <param name="role">Role of the caller.</param>
        /// <returns>Subscription. Dispose it to stop.</returns>
        public EventSubscription Subscribe(string? tenantId, RoleEnum role)
        {
            EventSubscription ret = new EventSubscription(tenantId, Require.Defined(role, nameof(role)), Remove);
            lock (_Lock) _Subscriptions.Add(ret);
            return ret;
        }

        /// <summary>
        /// Change what a subscription receives, and replay events it missed.
        /// </summary>
        /// <param name="subscription">Subscription.</param>
        /// <param name="runIds">Runs. Empty for all.</param>
        /// <param name="types">Event types. Empty for all.</param>
        /// <param name="afterSequence">Replay the events after this number. Null replays nothing.</param>
        /// <param name="instanceId">Instance the number came from.</param>
        /// <returns>False when the missed events are no longer kept, so the client has to read everything again.</returns>
        public bool Configure(EventSubscription subscription, IReadOnlyCollection<string> runIds, IReadOnlyCollection<string> types, long? afterSequence, string? instanceId)
        {
            Require.NotNull(runIds, nameof(runIds));
            Require.NotNull(types, nameof(types));
            Require.NotNull(subscription, nameof(subscription));
            lock (_Lock)
            {
                subscription.Filter(runIds, types);
                if (afterSequence == null) return true;
                long oldest = _Recent.Count > 0 ? _Recent.Peek().Sequence : _Sequence + 1;
                if ((instanceId != null && instanceId != InstanceId) || afterSequence.Value > _Sequence || afterSequence.Value + 1 < oldest) return false;
                foreach (ServerEvent item in _Recent.Where(e => e.Sequence > afterSequence.Value)) subscription.Offer(item);
                return true;
            }
        }

        private void Remove(EventSubscription subscription)
        {
            lock (_Lock) _Subscriptions.Remove(subscription);
        }
    }
}

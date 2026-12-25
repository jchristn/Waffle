namespace Waffle.Server.Telemetry
{
    using System;
    using System.Collections.Concurrent;
    using System.Collections.Generic;
    using System.Diagnostics.Metrics;
    using System.Linq;
    using System.Text;
    using Waffle.Server.Core;

    /// <summary>
    /// Collects the measurements of some meters and writes them in the text format of Prometheus. Histograms use the bounds
    /// their instruments advise, because a model needs minutes where the server needs milliseconds. Thread safe.
    /// </summary>
    public sealed class MetricsCollector : IDisposable
    {
        private readonly HashSet<string> _Meters;
        private readonly ConcurrentDictionary<string, MetricFamily> _Families = new ConcurrentDictionary<string, MetricFamily>(StringComparer.Ordinal);
        private readonly MeterListener _Listener = new MeterListener();
        private readonly object _Collecting = new object();
        private bool _Disposed = false;

        /// <summary>
        /// Names of every series that the meters can produce, whether or not they have a value yet.
        /// </summary>
        internal IReadOnlyList<string> SeriesNames
        {
            get { return _Families.Values.SelectMany(f => f.SeriesNames).Order(StringComparer.Ordinal).ToList(); }
        }

        /// <summary>
        /// Instantiate and start to listen.
        /// </summary>
        /// <param name="meters">Meter names.</param>
        public MetricsCollector(IEnumerable<string> meters)
        {
            _Meters = new HashSet<string>(Require.NotNull(meters, nameof(meters)), StringComparer.Ordinal);
            _Listener.InstrumentPublished = (instrument, listener) =>
            {
                if (!_Meters.Contains(instrument.Meter.Name)) return;
                MetricFamily family = new MetricFamily(instrument);
                listener.EnableMeasurementEvents(instrument, _Families.GetOrAdd(family.Name, family));
            };
            _Listener.SetMeasurementEventCallback<byte>((instrument, value, tags, state) => Record(state, value, tags));
            _Listener.SetMeasurementEventCallback<short>((instrument, value, tags, state) => Record(state, value, tags));
            _Listener.SetMeasurementEventCallback<int>((instrument, value, tags, state) => Record(state, value, tags));
            _Listener.SetMeasurementEventCallback<long>((instrument, value, tags, state) => Record(state, value, tags));
            _Listener.SetMeasurementEventCallback<float>((instrument, value, tags, state) => Record(state, value, tags));
            _Listener.SetMeasurementEventCallback<double>((instrument, value, tags, state) => Record(state, value, tags));
            _Listener.SetMeasurementEventCallback<decimal>((instrument, value, tags, state) => Record(state, (double)value, tags));
            _Listener.Start();
        }

        /// <summary>
        /// Read observed instruments and write every value.
        /// </summary>
        /// <returns>Text.</returns>
        public string Render()
        {
            StringBuilder ret = new StringBuilder();
            lock (_Collecting)
            {
                if (_Disposed) return "";
                foreach (MetricFamily family in _Families.Values) family.BeginCollection();
                try
                {
                    _Listener.RecordObservableInstruments();
                }
                catch (AggregateException)
                {
                    // An instrument that cannot be read has no value this time. The others were read.
                }
                foreach (MetricFamily family in _Families.Values.OrderBy(f => f.Name, StringComparer.Ordinal)) family.Render(ret);
            }
            return ret.ToString();
        }

        /// <inheritdoc />
        public void Dispose()
        {
            lock (_Collecting)
            {
                if (_Disposed) return;
                _Disposed = true;
                _Listener.Dispose();
            }
        }

        private static void Record(object? state, double value, ReadOnlySpan<KeyValuePair<string, object?>> tags)
        {
            ((MetricFamily)state!).Record(value, tags);
        }
    }
}

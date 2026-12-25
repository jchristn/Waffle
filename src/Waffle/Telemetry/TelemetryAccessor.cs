namespace Waffle.Telemetry
{
    using System;

    /// <summary>
    /// Reads and writes one catalog field of a record without reflection. Thread safe (immutable).
    /// </summary>
    internal sealed class TelemetryAccessor
    {
        internal TelemetryField Field { get; }

        internal Type ValueType { get; }

        internal Func<object, object?> Get { get; }

        internal Action<object, object?> Set { get; }

        internal TelemetryAccessor(TelemetryField field, Type valueType, Func<object, object?> get, Action<object, object?> set)
        {
            ArgumentNullException.ThrowIfNull(field);
            ArgumentNullException.ThrowIfNull(valueType);
            ArgumentNullException.ThrowIfNull(get);
            ArgumentNullException.ThrowIfNull(set);
            Field = field;
            ValueType = valueType;
            Get = get;
            Set = set;
        }
    }
}

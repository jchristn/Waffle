namespace Waffle.Execution
{
    using System;
    using System.Collections.Generic;
    using System.Threading;

    /// <summary>
    /// The reservations that the current asynchronous flow already holds. A subject can run an evaluation of its own inside a
    /// request; that evaluation must not wait for the request it is part of. Thread safe.
    /// </summary>
    internal sealed class BudgetFlow : IDisposable
    {
        private static readonly AsyncLocal<BudgetReservation?> _Current = new AsyncLocal<BudgetReservation?>();
        private readonly BudgetReservation? _Before;

        /// <summary>
        /// The innermost reservation of the flow, or null.
        /// </summary>
        internal static BudgetReservation? Current
        {
            get { return _Current.Value; }
        }

        /// <summary>
        /// Everything until Dispose happens for this reservation.
        /// </summary>
        /// <param name="held">Reservation. Not null.</param>
        internal BudgetFlow(BudgetReservation held)
        {
            Guard.NotNull(held, nameof(held));
            _Before = _Current.Value;
            _Current.Value = held;
        }

        /// <summary>
        /// The reservations of the flow, innermost first.
        /// </summary>
        /// <returns>Reservations.</returns>
        internal static HashSet<BudgetReservation> Held()
        {
            HashSet<BudgetReservation> ret = new HashSet<BudgetReservation>();
            for (BudgetReservation? r = _Current.Value; r != null && ret.Add(r); r = r.Outer)
            {
                // Each reservation knows the one it was made inside.
            }
            return ret;
        }

        /// <inheritdoc />
        public void Dispose()
        {
            _Current.Value = _Before;
        }
    }
}

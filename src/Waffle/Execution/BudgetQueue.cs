namespace Waffle.Execution
{
    using System;
    using System.Collections.Generic;
    using System.Linq;
    using System.Threading;
    using System.Threading.Tasks;

    /// <summary>
    /// Gives room in a budget in the order of asking. A request without room waits while other requests are in flight, because
    /// they set aside more than most of them use, and it is refused when nothing is in flight that could give room back.
    /// Nobody overtakes, so a large request is not passed by small ones for ever. Thread safe with the lock of the budget.
    /// </summary>
    internal sealed class BudgetQueue<TAsk, TRoom> where TRoom : class, IBudgetRoom
    {
        private readonly object _Lock;
        private readonly Func<TAsk, TRoom?> _Take;
        private readonly Func<TAsk, bool> _Closed;
        private readonly Action<TAsk> _Refuse;
        private readonly LinkedList<BudgetWaiter<TAsk, TRoom>> _Waiting = new LinkedList<BudgetWaiter<TAsk, TRoom>>();
        private readonly HashSet<TRoom> _Live = new HashSet<TRoom>();

        /// <summary>
        /// Create.
        /// </summary>
        /// <param name="sync">Lock of the budget. Not null.</param>
        /// <param name="take">Sets room aside, or returns null when there is none. Called with the lock held. Not null.</param>
        /// <param name="closed">Whether a request like this one is refused from now on. Called with the lock held. Not null.</param>
        /// <param name="refuse">Called with the lock held before a request is refused because nothing can give it room. Not null.</param>
        internal BudgetQueue(object sync, Func<TAsk, TRoom?> take, Func<TAsk, bool> closed, Action<TAsk> refuse)
        {
            _Lock = Guard.NotNull(sync, nameof(sync));
            _Take = Guard.NotNull(take, nameof(take));
            _Closed = Guard.NotNull(closed, nameof(closed));
            _Refuse = Guard.NotNull(refuse, nameof(refuse));
        }

        /// <summary>
        /// Requests that wait. Read it with the lock held.
        /// </summary>
        internal int Waiting
        {
            get { return _Waiting.Count; }
        }

        /// <summary>
        /// Ask for room.
        /// </summary>
        /// <param name="ask">What is asked for.</param>
        /// <param name="inside">Whether the request is part of the work that a room was given for. Not null.</param>
        /// <param name="token">Cancellation token.</param>
        /// <returns>The room, or null when it is refused.</returns>
        /// <exception cref="OperationCanceledException">Canceled before there was room.</exception>
        internal async Task<TRoom?> EnterAsync(TAsk ask, Func<TRoom, bool> inside, CancellationToken token)
        {
            ArgumentNullException.ThrowIfNull(inside);
            token.ThrowIfCancellationRequested();
            BudgetWaiter<TAsk, TRoom> waiter;
            lock (_Lock)
            {
                waiter = new BudgetWaiter<TAsk, TRoom>(ask, _Live.Where(inside).ToList());
                foreach (TRoom room in waiter.Inside) room.WaitingInside++;
                _Waiting.AddLast(waiter);
                Advance();
            }
            if (waiter.Answer.Task.IsCompleted) return await waiter.Answer.Task.ConfigureAwait(false);
            using (token.Register(() => Cancel(waiter, token))) return await waiter.Answer.Task.ConfigureAwait(false);
        }

        /// <summary>
        /// Room was given back or turned into real use. Call it with the lock held, after the numbers of the budget changed.
        /// </summary>
        /// <param name="room">Room. Not null.</param>
        internal void Leave(TRoom room)
        {
            ArgumentNullException.ThrowIfNull(room);
            _Live.Remove(room);
            Advance();
        }

        /// <summary>
        /// Answer every request that can be answered now. Call it with the lock held whenever the budget changed.
        /// </summary>
        internal void Advance()
        {
            while (_Waiting.First != null)
            {
                BudgetWaiter<TAsk, TRoom> first = _Waiting.First.Value;
                TRoom? room = null;
                if (!_Closed(first.Ask))
                {
                    room = _Take(first.Ask);
                    if (room == null && !_Closed(first.Ask))
                    {
                        if (_Live.Any(r => r.WaitingInside < 1)) return;
                        _Refuse(first.Ask);
                    }
                }
                _Waiting.RemoveFirst();
                foreach (TRoom outer in first.Inside) outer.WaitingInside--;
                if (room != null) _Live.Add(room);
                first.Answer.TrySetResult(room);
            }
        }

        private void Cancel(BudgetWaiter<TAsk, TRoom> waiter, CancellationToken token)
        {
            lock (_Lock)
            {
                if (!_Waiting.Remove(waiter)) return;
                foreach (TRoom outer in waiter.Inside) outer.WaitingInside--;
                waiter.Answer.TrySetCanceled(token);
                Advance();
            }
        }
    }
}

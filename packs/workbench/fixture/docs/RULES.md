# Rules

## Opening hours

| Day | Open |
|---|---|
| Monday to Thursday | 08:00-22:00 |
| Friday | 08:00-02:00 (Saturday morning) |
| Saturday | 09:00-18:00 |
| Sunday | closed |

## Cancelled and moved bookings

- A booking that was cancelled is not in `usage` and does not take time away in `free`.
- `invoice` leaves out a booking that was cancelled before its day. One that was cancelled on its day or later costs half.
- A booking that was moved counts once in every command, with its last day and time.

## invoice

- The time of each booking is rounded up to full quarter hours.
- An hour costs 8.00, or 6.00 when the booking starts at 18:00 or later.
- The plan gives a discount on the subtotal: `basic` 0%, `regular` 10%, `supporter` 25%.
- Half a cent is rounded up, for half prices and for discounts.
- Bookings are listed by day, then start, then number.

## free

- Lists the times of a day when the workshop is open and nobody has booked the bench.
- Leaves out times that are shorter than `--minimum` minutes (default 30).

## usage

- Adds the exact time of the bookings of a month for each bench, without rounding.
- When two bookings share a bench at the same time, both count.
- `Share` is that time as a part of the opening hours of the month, in whole percent, rounded down.

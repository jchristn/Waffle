# Data files

Text files with one record per line and ` | ` between the fields. Empty lines and lines that start with `#` are skipped.

## members.txt

`M-104 | Ines Okafor | regular`: number, name, plan (`basic`, `regular` or `supporter`).

## benches.txt

`B2 | Metal bench`: number, name.

## bookings.txt

A journal. Lines are added at the end and never changed.

| Line | Meaning |
|---|---|
| `book \| K-1 \| 2031-03-03 \| 09:00-11:10 \| B1 \| M-104` | New booking: number, day, time, bench, member |
| `move \| K-1 \| 2031-03-05 \| 10:00-12:00` | The booking gets this day and time instead of its old ones |
| `cancel \| K-1 \| 2031-03-04` | The booking was cancelled on this day |

- Each booking has its own number. A second `book` with the same number is an error, and so is a `move` or `cancel` for a
  number that was never booked.
- Times are `HH:MM` from `00:00` to `23:59`, in the files and in everything the program prints.
- An end that is earlier than the start is on the next day: `21:00-01:00` lasts four hours. An end equal to the start is
  an error.
- A booking belongs to the day on which it starts, and to the month of that day.
- Bookings of one bench may overlap, because members may share a bench.

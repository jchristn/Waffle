# Handover: `usage` shows too much time

The report: in a week with changes, `usage` shows more time for bench B1 than anybody worked there. I wrote two tests
for it in `tests/test_usage.py`. Both failed.

What I changed, in `benchbook/usage.py`:

```diff
-        if booking.month != month:
+        if booking.month != month or booking.cancelled is not None:
             continue
```

One of the two tests passes now. The other one is better than before but still two hours too high. The output of both
runs is in `test-output.txt`.

My guess is that the loop in `usage.py` has to leave out one more kind of booking. I did not have the time to look
into it, and I did not look at the other commands.

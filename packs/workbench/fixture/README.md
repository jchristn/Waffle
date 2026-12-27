# benchbook

Members of a shared workshop book benches. `benchbook` reads the bookings from text files and prints invoices, free
times and the use of the benches. Python 3.9 or later, standard library only; nothing is installed with pip.

```
python3 -B -m benchbook invoice --member M-104 --month 2031-03
python3 -B -m benchbook free --day 2031-03-14 --bench B2 --minimum 30
python3 -B -m benchbook usage --month 2031-03
```

`--data DIR` reads another folder than `data`. An error is printed on standard error and ends with exit code 2.

- `docs/FORMAT.md`: the data files
- `docs/RULES.md`: what each command counts and charges
- Tests: `python3 -B -m tests.run` from this folder. It runs every `test_*` method in `tests/test_*.py`.

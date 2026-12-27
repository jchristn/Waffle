# Logs of the power meters

Each bench has a power meter. The meters write readings to `logs/power.log`. When the file is full it becomes
`power.log.1`, the older `power.log.1` becomes `power.log.2`, and so on: the file with the highest number is the oldest.

## Two formats

Until an update of the meters, a reading was a line of text:

```
2031-03-10T08:15:00+01:00 id=70001 bench=B2 status=ok wh=145 note="drill press"
```

Since the update it is a JSON object on one line, with the same fields in any order:

```
{"id": 70002, "time": "2031-03-10T07:30:00Z", "bench": "B2", "status": "ok", "wh": 90, "note": ""}
```

- `time`: local time with its offset in the text format, UTC in the JSON format.
- `id`: the number of the reading. Each reading has its own. Two readings may be equal in everything else.
- `status`: `ok` or `failed`. The `wh` of a failed reading is not valid.
- `wh`: energy in watt hours, a whole number.
- `note`: free text. It may contain anything but a quotation mark and a line break.

## Rotation

- After each rotation the meters write the last readings again at the start of the new file, in the format of the new
  file. Such a reading is in two files but is one reading.
- The last line of a file can be cut off by the rotation. A whole text line ends with the closing quotation mark of the
  note, a whole JSON line with `}`. A line that was cut off does not count; its reading is written again in the next file.

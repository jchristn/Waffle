"""The commands."""

import argparse
import sys
from typing import List

from benchbook.days import parse_day, parse_month
from benchbook.directory import load_benches, load_members
from benchbook.errors import BenchbookError
from benchbook.free import free_spans
from benchbook.invoice import invoice_lines
from benchbook.journal import load_bookings
from benchbook.spans import format_span
from benchbook.usage import usage_lines


def _parser() -> argparse.ArgumentParser:
    parser = argparse.ArgumentParser(prog="benchbook", description="Bookings of the workshop benches.")
    commands = parser.add_subparsers(dest="command", required=True)
    invoice = commands.add_parser("invoice", help="the invoice of a member for a month")
    invoice.add_argument("--member", required=True)
    invoice.add_argument("--month", required=True)
    free = commands.add_parser("free", help="free times of the benches on a day")
    free.add_argument("--day", required=True)
    free.add_argument("--bench", help="only this bench")
    free.add_argument("--minimum", type=int, default=30, help="shortest time in minutes")
    usage = commands.add_parser("usage", help="booked time of each bench in a month")
    usage.add_argument("--month", required=True)
    for command in (invoice, free, usage):
        command.add_argument("--data", default="data", help="folder with the data files")
    return parser


def _run(args: argparse.Namespace) -> List[str]:
    members, benches = load_members(args.data), load_benches(args.data)
    bookings = load_bookings(args.data)
    for booking in bookings:
        if booking.member not in members or booking.bench not in benches:
            raise BenchbookError("booking " + booking.number + " has an unknown member or bench")
    if args.command == "invoice":
        if args.member not in members:
            raise BenchbookError("unknown member: " + args.member)
        return invoice_lines(members[args.member], parse_month(args.month), bookings)
    if args.command == "usage":
        return usage_lines(parse_month(args.month), benches, bookings)
    if args.minimum < 1:
        raise BenchbookError("--minimum must be 1 or more")
    if args.bench is not None and args.bench not in benches:
        raise BenchbookError("unknown bench: " + args.bench)
    day = parse_day(args.day)
    lines = []
    for bench in sorted(benches) if args.bench is None else [args.bench]:
        spans = free_spans(bench, day, args.minimum, bookings)
        lines.append(bench + ": " + (", ".join(format_span(*span) for span in spans) or "nothing free"))
    return lines


def main(argv: List[str]) -> int:
    """Run a command and return the exit code."""
    args = _parser().parse_args(argv)
    try:
        lines = _run(args)
    except BenchbookError as error:
        print("benchbook: " + str(error), file=sys.stderr)
        return 2
    print("\n".join(lines))
    return 0

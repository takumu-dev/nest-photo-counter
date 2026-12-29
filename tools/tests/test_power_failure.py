"""Tests of the power failure test: the disk that loses data, and the comparison after a start."""

import random
import sys
import unittest

from repository import ROOT

sys.path.insert(0, str(ROOT / "tools"))

from power_failure import BLOCK, Disk, Record, count_until_stop

OLD, NEW = b"o" * BLOCK, b"n" * BLOCK


class DiskTest(unittest.TestCase):
    def setUp(self) -> None:
        self.disk = Disk(OLD * 100, random.Random(1), flush_seconds=0)

    def stop_and_start(self) -> list[bytes]:
        self.disk.cut_power()
        self.disk.give_power()
        return [self.disk.read(number * BLOCK, BLOCK) for number in range(100)]

    def test_a_flushed_write_stays(self) -> None:
        self.disk.write(0, NEW * 100)
        self.assertTrue(self.disk.flush())
        self.assertEqual(self.stop_and_start(), [NEW] * 100)

    def test_a_write_through_the_cache_stays_and_does_not_keep_other_writes(self) -> None:
        kept = set()
        for _ in range(20):
            self.disk = Disk(OLD * 100, random.Random(len(kept)), flush_seconds=0)
            self.disk.write(BLOCK, NEW * 99)
            self.disk.write(0, NEW, through=True)
            blocks = self.stop_and_start()
            self.assertEqual(blocks[0], NEW)
            kept.add(blocks.count(NEW))
        self.assertLess(min(kept), 100)

    def test_a_stop_loses_all_or_some_writes_that_are_not_flushed(self) -> None:
        kept = []
        for seed in range(20):
            self.disk = Disk(OLD * 100, random.Random(seed), flush_seconds=0)
            self.disk.write(0, NEW * 100)
            kept.append(self.stop_and_start().count(NEW))
        self.assertIn(0, kept)
        self.assertTrue(any(0 < number < 100 for number in kept))

    def test_nothing_reaches_the_disk_without_power(self) -> None:
        self.disk.write(0, NEW)
        self.disk.cut_power()
        self.assertFalse(self.disk.write(BLOCK, NEW))
        self.assertFalse(self.disk.flush())
        self.disk.give_power()
        self.assertEqual(self.disk.read(BLOCK, BLOCK), OLD)


class RecordTest(unittest.TestCase):
    def setUp(self) -> None:
        self.record = Record()
        self.record.shows("a")
        self.record.will_change("a", "1")
        self.record.mark_saved()
        self.record.will_change("a", "2")
        self.record.will_change("a", "3")

    def problems(self, found: dict[str, str], last: str | None = "a") -> int:
        self.record.compare(found, last)
        return len(self.record.problems)

    def test_the_saved_count_or_a_later_one_is_right(self) -> None:
        for text in ("1", "2", "3"):
            self.setUp()
            self.assertEqual(self.problems({"a": text}), 0)

    def test_a_lost_count_is_a_problem(self) -> None:
        self.assertEqual(self.problems({}), 1)

    def test_an_old_count_is_a_problem(self) -> None:
        self.record.mark_saved()
        self.assertEqual(self.problems({"a": "1"}), 1)

    def test_a_count_that_nobody_made_is_a_problem(self) -> None:
        self.assertEqual(self.problems({"a": "1", "b": "5"}), 1)

    def test_an_other_photo_at_the_start_is_a_problem(self) -> None:
        self.assertEqual(self.problems({"a": "1"}, last="b"), 1)

    def test_during_a_move_only_these_two_photos_are_right(self) -> None:
        for last, problems in (("a", 0), ("b", 0), ("c", 1), (None, 1)):
            self.setUp()
            self.record.will_go("b")
            self.assertEqual(self.problems({"a": "1"}, last=last), problems)

    def test_the_first_photo_after_a_start_is_the_last_photo(self) -> None:
        self.record.compare({"a": "1"}, "a")
        self.record.shows("b")
        self.assertEqual(len(self.record.problems), 1)

    def test_copies_that_are_gone_or_damaged_are_a_problem(self) -> None:
        for copies, problems in (((1, 2, 3), 0), ((2, 2), 0), ((3, 2), 1), ((10, 11), 1)):
            self.setUp()
            for number in copies:
                self.record.has_copies(number, 0, "")
            self.assertEqual(len(self.record.problems), problems, copies)
        self.record.has_copies(11, 1, "")
        self.assertEqual(len(self.record.problems), 2)

    def test_the_next_stop_compares_with_the_counts_of_this_start(self) -> None:
        self.assertEqual(self.problems({"a": "3"}), 0)
        self.assertEqual(self.problems({"a": "1"}), 1)


class FakeComputer:
    """Gives lines. After them, its output ends as if the computer is off."""

    def __init__(self, lines: str, is_stopped: bool) -> None:
        self._lines = iter(lines.splitlines())
        self.is_stopped = is_stopped
        self.stops = 0

    def read_line(self) -> str:
        for line in self._lines:
            return line
        raise EOFError

    def stop_hard_after(self, _seconds: float) -> None:
        self.stops += 1

    def send(self, _line: str) -> None:
        pass


FIRST_START = "START\nCOPIES 0 0 \nSHOWS a\nWILL 1 a\t1\nASK\nSAVED 1\nGO b\nASK\nSHOWS b"
NEXT_START = "START\nCOUNT a\t1\nCOPIES 1 0 \nLAST b\nSHOWS b\nWILL 2 b\t7\nASK\nSAVED 2"


class StartTest(unittest.TestCase):
    def setUp(self) -> None:
        self.record = Record()

    def start(self, lines: str, is_stopped: bool = True, **options: bool) -> FakeComputer:
        computer = FakeComputer(lines, is_stopped)
        count_until_stop(computer, self.record, 1, **options)
        return computer

    def test_each_start_compares_the_changes_of_the_starts_before_it(self) -> None:
        self.assertEqual(self.start(FIRST_START).stops, 1)
        self.assertEqual(self.record.compared_changes, 0)
        self.start(NEXT_START)
        self.assertEqual((self.record.problems, self.record.compared_changes), ([], 1))

    def test_a_lost_change_is_a_problem(self) -> None:
        self.start(FIRST_START)
        self.start(NEXT_START.replace("COUNT a\t1\n", ""))
        self.assertEqual(self.record.problems, ["a: found None, saved 1"])

    def test_the_last_start_makes_no_changes_that_nobody_compares(self) -> None:
        self.start(FIRST_START)
        self.assertEqual(self.start(NEXT_START, is_last=True).stops, 0)
        self.assertEqual((self.record.saved_changes, self.record.compared_changes), (1, 1))

    def test_a_stop_during_the_start_does_not_lose_the_changes_to_compare(self) -> None:
        self.start(FIRST_START)
        self.start("START\nCOPIES 1 0 ", at_start=True)
        self.start(NEXT_START.replace("COUNT a\t1\n", ""))
        self.assertEqual(len(self.record.problems), 1)

    def test_an_end_that_is_not_the_stop_is_a_problem(self) -> None:
        self.start(FIRST_START + "\nKernel panic", is_stopped=False)
        self.assertEqual(len(self.record.problems), 1)

    def test_an_error_of_the_app_is_a_problem(self) -> None:
        self.start(FIRST_START + "\nERROR System.IO.IOException")
        self.assertEqual(self.record.problems, ["ERROR System.IO.IOException"])


if __name__ == "__main__":
    unittest.main()

"""Tests of the parts of the power failure test that decide: the disk that loses data, and the comparison."""

import random
import sys
import unittest

from repository import ROOT

sys.path.insert(0, str(ROOT / "tools"))

from power_failure import BLOCK, Disk, Record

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
        self.record.is_saved()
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
        self.record.is_saved()
        self.assertEqual(self.problems({"a": "1"}), 1)

    def test_a_count_that_nobody_made_is_a_problem(self) -> None:
        self.assertEqual(self.problems({"a": "1", "b": "5"}), 1)

    def test_an_other_photo_at_the_start_is_a_problem(self) -> None:
        self.assertEqual(self.problems({"a": "1"}, last="b"), 1)

    def test_during_a_move_both_photos_are_right(self) -> None:
        self.record.goes()
        self.assertEqual(self.problems({"a": "1"}, last="b"), 0)

    def test_the_next_stop_compares_with_the_counts_of_this_start(self) -> None:
        self.assertEqual(self.problems({"a": "3"}), 0)
        self.assertEqual(self.problems({"a": "1"}), 1)


if __name__ == "__main__":
    unittest.main()

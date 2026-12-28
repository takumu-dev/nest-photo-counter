"""Runs the tests of the tools. Most of their time is waiting for git, so they run in parallel."""

import sys
import unittest
from collections.abc import Iterator
from concurrent.futures import ThreadPoolExecutor
from pathlib import Path


def tests(suite: unittest.TestSuite) -> Iterator[unittest.TestCase]:
    for item in suite:
        if isinstance(item, unittest.TestSuite):
            yield from tests(item)
        else:
            yield item


def run(test: unittest.TestCase) -> unittest.TestResult:
    result = unittest.TestResult()
    test.run(result)
    return result


def main() -> int:
    folder = str(Path(__file__).parent / "tests")
    cases = list(tests(unittest.defaultTestLoader.discover(folder)))
    if not cases:
        sys.exit("There are no tests of the tools.")
    with ThreadPoolExecutor(8) as pool:
        results = list(pool.map(run, cases))
    failed = [problem for result in results for problem in result.failures + result.errors]
    for test, text in failed:
        print(f"FAILED: {test}\n{text}", file=sys.stderr)
    print(f"Tests of the tools: {len(cases)} run, {len(failed)} failed.")
    return 1 if failed else 0


if __name__ == "__main__":
    sys.exit(main())

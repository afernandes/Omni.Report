import unittest

from document_reuse import check_runs, compare_misses, project, reuse_frequency, stats, summarize_bursts


class DocumentReuseTests(unittest.TestCase):
    def test_reuse_frequency_mixed_visits_counts_only_repeat_visits(self):
        self.assertEqual(reuse_frequency({"1": 10, "3": 5}), {
            "visits": 25, "revisions": 15, "potentialHits": 10
        })

    def test_reuse_frequency_invalid_or_identifying_input_rejects_data(self):
        for item in ({}, {"customer": 4}, {"1": True}, {"2": 0}, {"0": 2}, {"01": 1}):
            with self.subTest(item=item), self.assertRaises(ValueError):
                reuse_frequency(item)

    def test_project_two_revisions_charges_writes_once_per_revision(self):
        row = {"prepareFirstMs": 100, "retainedMs": 1, "saveMs": 140, "reopenMs": 15}
        self.assertEqual(project(row, reuse_frequency({"1": 1, "3": 1})), {
            "baselineMs": 400, "retainedMs": 202, "persistedMs": 510
        })

    def test_stats_short_series_omits_tail_estimate(self):
        self.assertIsNone(stats([1, 3, 2])["p95"])
        self.assertEqual(stats(range(1, 21)), {"samples": 20, "p50": 10.5, "p95": 19})

    def test_check_runs_duplicate_run_rejects_incomplete_series(self):
        with self.assertRaises(ValueError):
            check_runs([{"run": 1}, {"run": 1}], 2)

    def test_compare_misses_slower_tail_flags_regression_without_hiding_read_savings(self):
        groups = {}
        for n in (1, 4, 16):
            for keys in {1, n}:
                groups[f"{n}-{keys}-independent"] = {"reads": n, "latencyMs": {"p95": 100}}
                groups[f"{n}-{keys}-miss"] = {"reads": keys, "latencyMs": {"p95": 106}}
        comparison = compare_misses(groups)["16-1"]
        self.assertFalse(comparison["withinFivePercent"])
        self.assertEqual(15, comparison["avoidedReads"])

    def test_summarize_bursts_distinct_keys_require_independent_reads(self):
        rows = [{"scenario": "burst", "run": 1, "mode": mode, "count": 10,
                 "consumers": n, "keys": keys, "latencyMs": [1] * n, "elapsedMs": 2,
                 "peakBytes": 2, "allocatedBytes": 1,
                 "reads": n if mode == "independent" else keys if mode == "miss" else 0}
                for n in (1, 4, 16) for keys in sorted({1, n})
                for mode in ("independent", "miss", "retained", "reopened")]
        summary = summarize_bursts(rows, 10, 1)
        self.assertEqual(16, summary["16-16-miss"]["reads"])
        self.assertEqual(1, summary["16-1-miss"]["reads"])
        rows[-3]["reads"] = 1
        with self.assertRaises(ValueError):
            summarize_bursts(rows, 10, 1)


if __name__ == "__main__":
    unittest.main()

"""Executable examples for the proposed single-layout contract. No report code is run."""

import json
import unittest
from pathlib import Path

from jsonschema import Draft202012Validator

ROOT = Path(__file__).resolve().parents[2] / "schemas" / "omni" / "1.0"


def read_json(path):
    return json.loads((ROOT / path).read_text(encoding="utf-8"))


def validator(name):
    schema = read_json(f"{name}.schema.json")
    Draft202012Validator.check_schema(schema)
    return Draft202012Validator(schema)


class NativeContractTests(unittest.TestCase):
    @classmethod
    def setUpClass(cls):
        cls.report = validator("report")
        cls.manifest = validator("manifest")

    def setUp(self):
        self.sales = read_json("examples/Sales.omnireport.json")
        self.matrix = self.sales["detail"]["elements"][0]
        self.receipt = read_json("examples/Receipt/report.json")

    def test_Validate_StandaloneMatrixWithExternalCell_AcceptsDefinition(self):
        self.report.validate(self.sales)

    def test_Validate_ContinuousReceiptWithUnboundDetail_ResolvesModule(self):
        manifest = read_json("examples/Receipt/manifest.json")
        self.manifest.validate(manifest)
        self.report.validate(self.receipt)
        self.assertEqual(manifest["schemaVersion"], self.receipt["schemaVersion"])
        resource = self.receipt["resources"][0]
        self.assertEqual(resource["id"], self.receipt["scripts"][0]["source"]["$resource"])
        self.assertTrue((ROOT / "examples/Receipt" / resource["path"]).is_file())

    def test_Validate_UnsupportedRoot_RejectsDefinition(self):
        for key, value in [
            ("format", "repjson"),
            ("schemaVersion", "99.0"),
            ("pages", []),
            ("futureOption", True),
        ]:
            with self.subTest(key=key):
                self.assertFalse(self.report.is_valid({**self.sales, key: value}))

    def test_Validate_InvalidMeasureSpan_RejectsMatrix(self):
        self.matrix["properties"]["cells"][1]["rowSpan"] = 0
        self.assertFalse(self.report.is_valid(self.sales))

    def test_Validate_UnversionedExternalCell_RejectsMatrix(self):
        del self.matrix["properties"]["cells"][0]["content"]["componentVersion"]
        self.assertFalse(self.report.is_valid(self.sales))

    def test_Validate_InvalidBinding_RejectsExpression(self):
        for value in [{"$expr": " "}, {"$expr": "true", "$literal": "true"}]:
            with self.subTest(value=value):
                self.matrix["visible"] = value
                self.assertFalse(self.report.is_valid(self.sales))

    def test_Validate_AmbiguousResource_RejectsDefinition(self):
        self.receipt["resources"][0]["base64"] = "YQ=="
        self.assertFalse(self.report.is_valid(self.receipt))

    def test_Validate_ResourceOutsidePackage_RejectsPath(self):
        for path in ["scripts/../Main.lua", "/Main.lua", "https://example.org/Main.lua"]:
            with self.subTest(path=path):
                self.receipt["resources"][0]["path"] = path
                self.assertFalse(self.report.is_valid(self.receipt))

    def test_Validate_MultipleDecimalDefaults_RequiresMultipleValuesEnabled(self):
        parameter = self.sales["parameters"][0]
        parameter["defaultValue"] = ["0.10", "0.20"]
        self.assertFalse(self.report.is_valid(self.sales))
        parameter["allowMultiple"] = True
        self.report.validate(self.sales)

    def test_Validate_NullDefault_RequiresNullableParameter(self):
        parameter = self.sales["parameters"][0]
        parameter["defaultValue"] = None
        self.assertFalse(self.report.is_valid(self.sales))
        parameter["nullable"] = True
        self.report.validate(self.sales)

    def test_Validate_WrongEntryPoint_RejectsManifest(self):
        manifest = read_json("examples/Receipt/manifest.json")
        manifest["entryPoint"] = "../report.json"
        self.assertFalse(self.manifest.is_valid(manifest))

    def test_Validate_UnstableParameterRepresentation_RejectsDefinition(self):
        for parameter in [
            {"type": "System.Decimal, System.Private.CoreLib"},
            {"type": "decimal", "defaultValue": 12.5},
            {"type": "decimal", "defaultValue": "12,50"},
        ]:
            with self.subTest(parameter=parameter):
                self.sales["parameters"] = [{"name": "Minimum", **parameter}]
                self.assertFalse(self.report.is_valid(self.sales))

    def test_Validate_NativeAndLegacyFormats_AreDistinct(self):
        legacy = ROOT.parents[2] / "tests/Reporting.Serialization.Tests/Tablix/Fixtures/Sales.repjson"
        self.assertFalse(self.report.is_valid(json.loads(legacy.read_text(encoding="utf-8-sig"))))


if __name__ == "__main__":
    unittest.main()

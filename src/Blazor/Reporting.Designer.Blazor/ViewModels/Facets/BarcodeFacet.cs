using Reporting.Common;
using Reporting.Elements;
using Reporting.Geometry;

namespace Reporting.Designer.Blazor.ViewModels;

/// <summary>Linear barcodes, Data Matrix and QR. Both are <see cref="BarcodeElement"/>, but QR is a separate designer kind
/// so the toolbox / outline / property grid can give it dedicated affordances.</summary>
internal sealed class BarcodeFacet : ElementFacet
{
    internal override IReadOnlyList<DesignerElementKind> Kinds =>
        [DesignerElementKind.Barcode, DesignerElementKind.QrCode];

    internal override bool Owns(ReportElement element) => element is BarcodeElement;

    internal override ReportElement Build(ElementViewModel vm) => vm.Kind == DesignerElementKind.QrCode
        ? new BarcodeElement
        {
            Angle = vm.Content.Angle,
            Bounds = vm.Bounds,
            Gs1 = vm.Gs1,
            Expression = vm.Content.Expression,
            Symbology = BarcodeSymbology.QrCode,
            QrEcc = vm.QrEcc,
            ShowText = false, // QR has no human-readable text strip
        }
        : new BarcodeElement
        {
            Angle = vm.Content.Angle,
            Bounds = vm.Bounds,
            Gs1 = vm.Gs1,
            Expression = vm.Content.Expression,
            // Honour the picked 1D symbology; if the user accidentally set QrCode on a Barcode-kind element
            // via direct property binding, force back to Code128 — the QrCode kind is the canonical place for QR.
            Symbology = vm.Symbology == BarcodeSymbology.QrCode ? BarcodeSymbology.Code128 : vm.Symbology,
            MatrixShape = vm.MatrixShape,
            MatrixColumns = vm.MatrixColumns,
            MatrixRows = vm.MatrixRows,
            Pdf417Rows = vm.Pdf417Rows,
            Pdf417Columns = vm.Pdf417Columns,
            Pdf417RowHeight = vm.Pdf417RowHeight,
            Pdf417ErrorCorrection = vm.Pdf417ErrorCorrection,
            Pdf417Compaction = vm.Pdf417Compaction,
            InputMode = vm.InputMode,
            QuietZoneModules = vm.QuietZoneModules,
            TextEncoding = vm.TextEncoding,
            ShowText = vm.BarcodeShowText,
        };

    internal override void Read(ElementViewModel vm, ReportElement element)
    {
        var bc = (BarcodeElement)element;
        vm.Content.Angle = bc.Angle;
        vm.Content.Expression = bc.Expression;
        vm.Symbology = bc.Symbology;
        vm.Gs1 = bc.Gs1;
        vm.QrEcc = bc.QrEcc;
        vm.MatrixShape = bc.MatrixShape;
        vm.MatrixColumns = bc.MatrixColumns;
        vm.MatrixRows = bc.MatrixRows;
        vm.Pdf417Rows = bc.Pdf417Rows;
        vm.Pdf417Columns = bc.Pdf417Columns;
        vm.Pdf417RowHeight = bc.Pdf417RowHeight;
        vm.Pdf417ErrorCorrection = bc.Pdf417ErrorCorrection;
        vm.Pdf417Compaction = bc.Pdf417Compaction;
        vm.InputMode = bc.InputMode;
        vm.QuietZoneModules = bc.QuietZoneModules;
        vm.TextEncoding = bc.TextEncoding;
        vm.BarcodeShowText = bc.ShowText;
    }
}

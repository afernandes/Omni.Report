using Reporting.CodeFirst;
using Reporting.Elements;
using Reporting.Styling;

namespace Reporting.Samples.CodeFirst.Reports;

public static class Sample33_RichContract
{
    public const string SourceName = "ServiceAgreements";

    public static Report Build()
    {
        var agreements = new[] { new { Client = "North Studio", Provider = "West Works", Fee = 2450m } };
        return ReportBuilder.Create("Service agreement")
            .Page(p => p.CustomPaper("Agreement", 155, 160).Margins(14))
            .DataSource(SourceName, agreements).DetailDataSet(SourceName)
            .PageHeader(h => h.Height(13).Label("SERVICE AGREEMENT     /     DEMO")
                .At(0, 0).Size(127, 9).Font("Arial", 11, FontStyle.Bold).Color(Color.FromHex("#164E63")))
            .PageFooter(f => f.Height(9).Text("North Studio     /     Page {Page.Number} of {Page.Total}")
                .At(0, 2).Size(127, 7).Font("Arial", 9))
            .Detail(d => d.Height(8).Text(WriteAgreement).At(0, 0).Size(127, 8)
                .Font("Arial", 11).ElementCanGrow().ElementCanBreak())
            .Build();
    }

    private static void WriteAgreement(FormattedTextBuilder text)
    {
        var ink = Color.FromHex("#164E63");
        text.Paragraph(p => p.Expression("Fields.Client", r => r.Bold().Bookmark("parties"))
            .Literal(" engages ").Expression("Fields.Provider", r => r.Bold())
            .Literal(" to prepare the spring catalogue. The project fee is ")
            .Expression("Fields.Fee", r => r.Bold().Format("C2").Color(ink)).Literal("."));

        (string Heading, string Body)[] clauses =
        [
            ("Scope", "The catalogue includes a cover, a product index and twelve product pages. Each product page includes one photograph and a short description."),
            ("Source material", "The client supplies approved images, prices and descriptions before design begins. The provider flags missing assets in the shared inventory."),
            ("Schedule", "The first proof is due ten working days after the complete inventory arrives. Both parties confirm changes to the schedule in writing."),
            ("Review", "The client assigns one reviewer to collect comments. Each round ends with a single list of corrections, grouped by page and product number."),
            ("Revisions", "The project includes two rounds of corrections. Additional concepts require a separate estimate and approval before work starts."),
            ("Proofs", "Each proof carries a revision number. The reviewer confirms the product names, prices and page order before approving the final edition."),
            ("Delivery", "The provider supplies a print edition and a smaller screen edition. Both editions use the same approved copy and product photographs."),
            ("Acceptance", "The client checks the files against the approved proof within five working days and reports any differences using the revision number."),
            ("Archive", "The provider keeps the approved files for ninety days after delivery. The client stores a copy of the final edition with the source inventory."),
            ("Closeout", "The project closes when the client confirms receipt of both editions. The parties record outstanding requests in a separate brief.")
        ];
        for (int i = 0; i < clauses.Length; i++)
        {
            var (heading, body) = clauses[i];
            text.Paragraph(p => p.SpaceBefore(4).SpaceAfter(1).LineSpacing(0.6).FirstLineIndent(3)
                .Literal($"{i + 1}. {heading}. ", r => r.Bold().Color(ink)).Literal(body));
        }
        text.Paragraph(p => p.SpaceBefore(4).Literal("Back to parties",
            r => r.Underline().Color(ink).Action(ElementAction.ToBookmark("parties"))));
    }
}

using System.Globalization;
using System.IO.Compression;
using System.Text;
using System.Text.Json;
using System.Xml.Linq;
using InventoryAPI.Models;

namespace InventoryAPI.Services;

// Open XML inline strings preserve arbitrary user text without creating formula cells.
public static class SalesReportWorkbook
{
    private static readonly XNamespace N = "http://schemas.openxmlformats.org/spreadsheetml/2006/main";
    public static byte[] Build(IReadOnlyList<SalesDailyReport> reports)
    {
        var summary = new List<object[]> { new object[] { "رقم التقرير", "التاريخ", "المندوب", "المهام المنجزة", "النسبة %", "الاتصالات", "الزيارات", "العملاء الجدد", "عروض الأسعار", "الطلبات المؤكدة", "المبيعات SAR", "المعوقات" } };
        var contacts = new List<object[]> { new object[] { "رقم التقرير", "ترتيب العميل", "الاسم", "نوع التواصل", "النتيجة", "الملاحظات" } };
        foreach (var r in reports)
        {
            var tasks = (JsonSerializer.Deserialize<int[]>(r.TasksJson) ?? []).Distinct().ToArray();
            summary.Add(new object[] { r.Id, r.ReportDate.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture), r.RepresentativeName,
                string.Join("، ", tasks.Select(x => SalesReportRules.Tasks[x - 1])), tasks.Length * 10, r.Calls, r.Visits, r.NewCustomers, r.Quotations, r.ConfirmedOrders, r.Sales, r.Notes });
            var i = 0; foreach (var c in JsonSerializer.Deserialize<SalesReportContact[]>(r.ContactsJson) ?? [])
                contacts.Add(new object[] { r.Id, ++i, c.CustomerName, c.ContactType, c.CustomerPhone, c.Notes });
        }
        using var stream = new MemoryStream();
        using (var zip = new ZipArchive(stream, ZipArchiveMode.Create, true))
        {
            void Add(string path, string content) { using var writer = new StreamWriter(zip.CreateEntry(path).Open(), new UTF8Encoding(false)); writer.Write(content); }
            Add("[Content_Types].xml", "<Types xmlns=\"http://schemas.openxmlformats.org/package/2006/content-types\"><Default Extension=\"rels\" ContentType=\"application/vnd.openxmlformats-package.relationships+xml\"/><Default Extension=\"xml\" ContentType=\"application/xml\"/><Override PartName=\"/xl/workbook.xml\" ContentType=\"application/vnd.openxmlformats-officedocument.spreadsheetml.sheet.main+xml\"/><Override PartName=\"/xl/styles.xml\" ContentType=\"application/vnd.openxmlformats-officedocument.spreadsheetml.styles+xml\"/><Override PartName=\"/xl/worksheets/sheet1.xml\" ContentType=\"application/vnd.openxmlformats-officedocument.spreadsheetml.worksheet+xml\"/><Override PartName=\"/xl/worksheets/sheet2.xml\" ContentType=\"application/vnd.openxmlformats-officedocument.spreadsheetml.worksheet+xml\"/></Types>");
            Add("_rels/.rels", "<Relationships xmlns=\"http://schemas.openxmlformats.org/package/2006/relationships\"><Relationship Id=\"rId1\" Type=\"http://schemas.openxmlformats.org/officeDocument/2006/relationships/officeDocument\" Target=\"xl/workbook.xml\"/></Relationships>");
            Add("xl/workbook.xml", "<workbook xmlns=\"http://schemas.openxmlformats.org/spreadsheetml/2006/main\" xmlns:r=\"http://schemas.openxmlformats.org/officeDocument/2006/relationships\"><sheets><sheet name=\"تقارير\" sheetId=\"1\" r:id=\"rId1\"/><sheet name=\"تواصل\" sheetId=\"2\" r:id=\"rId2\"/></sheets></workbook>");
            Add("xl/_rels/workbook.xml.rels", "<Relationships xmlns=\"http://schemas.openxmlformats.org/package/2006/relationships\"><Relationship Id=\"rId1\" Type=\"http://schemas.openxmlformats.org/officeDocument/2006/relationships/worksheet\" Target=\"worksheets/sheet1.xml\"/><Relationship Id=\"rId2\" Type=\"http://schemas.openxmlformats.org/officeDocument/2006/relationships/worksheet\" Target=\"worksheets/sheet2.xml\"/><Relationship Id=\"rId3\" Type=\"http://schemas.openxmlformats.org/officeDocument/2006/relationships/styles\" Target=\"styles.xml\"/></Relationships>");
            Add("xl/styles.xml", "<styleSheet xmlns=\"http://schemas.openxmlformats.org/spreadsheetml/2006/main\"><fonts count=\"1\"><font><sz val=\"11\"/><name val=\"Arial\"/></font></fonts><fills count=\"2\"><fill><patternFill patternType=\"none\"/></fill><fill><patternFill patternType=\"gray125\"/></fill></fills><borders count=\"1\"><border/></borders><cellStyleXfs count=\"1\"><xf/></cellStyleXfs><cellXfs count=\"2\"><xf xfId=\"0\"/><xf xfId=\"0\" numFmtId=\"4\" applyNumberFormat=\"1\"/></cellXfs><cellStyles count=\"1\"><cellStyle name=\"Normal\" xfId=\"0\" builtinId=\"0\"/></cellStyles></styleSheet>");
            Add("xl/worksheets/sheet1.xml", Sheet(summary, 10)); Add("xl/worksheets/sheet2.xml", Sheet(contacts, -1));
        }
        return stream.ToArray();
    }
    private static string Sheet(List<object[]> rows, int moneyColumn)
    {
        var data = new XElement(N + "sheetData");
        for (var i = 0; i < rows.Count; i++)
        {
            var row = new XElement(N + "row", new XAttribute("r", i + 1));
            for (var j = 0; j < rows[i].Length; j++)
            {
                var value = rows[i][j]; var cell = new XElement(N + "c");
                if (value is string s) cell.Add(new XAttribute("t", "inlineStr"), new XElement(N + "is", new XElement(N + "t", new XAttribute(XNamespace.Xml + "space", "preserve"), Clean(s))));
                else { if (j == moneyColumn) cell.Add(new XAttribute("s", 1)); cell.Add(new XElement(N + "v", Convert.ToString(value, CultureInfo.InvariantCulture))); }
                row.Add(cell);
            }
            data.Add(row);
        }
        return new XElement(N + "worksheet", new XElement(N + "sheetViews", new XElement(N + "sheetView", new XAttribute("workbookViewId", 0), new XAttribute("rightToLeft", 1))), data).ToString();
    }
    private static string Clean(string s) => string.Concat(s.Where(c => c is '\t' or '\n' or '\r' || c >= 0x20));
}


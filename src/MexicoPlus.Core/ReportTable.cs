using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.IO.Compression;
using System.Linq;
using System.Security;
using System.Text;

namespace MexicoPlus.Core
{
    /// <summary>Tableau de résultats. Chaque ligne peut désigner des éléments Revit.</summary>
    public sealed class ReportTable
    {
        public ReportTable(string title, params string[] columns) { Title = title; Columns = columns; }
        public string Title { get; }
        public string[] Columns { get; }
        public List<object[]> Rows { get; } = new List<object[]>();
        public List<long[]> Ids { get; } = new List<long[]>();
        /// <summary>Index des colonnes quantité, prix unitaire et montant (DQE) ; -1 si absent.</summary>
        public int QuantityColumn { get; set; } = -1;
        public int PriceColumn { get; set; } = -1;
        public int TotalColumn { get; set; } = -1;

        public void Add(IEnumerable<long> ids, params object[] cells)
        {
            if (cells.Length != Columns.Length) throw new ArgumentException("Nombre de cellules incorrect.");
            Rows.Add(cells);
            Ids.Add(ids == null ? Array.Empty<long>() : ids.ToArray());
        }

        public static string Format(object value) =>
            value is double d ? d.ToString("0.###", CultureInfo.GetCultureInfo("fr-FR")) : Convert.ToString(value, CultureInfo.InvariantCulture) ?? "";
    }

    /// <summary>Classeur .xlsx minimal, sans dépendance.</summary>
    public static class XlsxWriter
    {
        public static void Write(Stream stream, ReportTable t)
        {
            using var zip = new ZipArchive(stream, ZipArchiveMode.Create, true);
            void Part(string name, string xml)
            {
                using var w = new StreamWriter(zip.CreateEntry(name).Open(), new UTF8Encoding(false));
                w.Write("<?xml version=\"1.0\" encoding=\"UTF-8\"?>" + xml);
            }
            const string ns = "http://schemas.openxmlformats.org/";
            Part("[Content_Types].xml", "<Types xmlns=\"" + ns + "package/2006/content-types\"><Default Extension=\"rels\" ContentType=\"application/vnd.openxmlformats-package.relationships+xml\"/><Default Extension=\"xml\" ContentType=\"application/xml\"/><Override PartName=\"/xl/workbook.xml\" ContentType=\"application/vnd.openxmlformats-officedocument.spreadsheetml.sheet.main+xml\"/><Override PartName=\"/xl/worksheets/sheet1.xml\" ContentType=\"application/vnd.openxmlformats-officedocument.spreadsheetml.worksheet+xml\"/><Override PartName=\"/xl/styles.xml\" ContentType=\"application/vnd.openxmlformats-officedocument.spreadsheetml.styles+xml\"/></Types>");
            Part("_rels/.rels", "<Relationships xmlns=\"" + ns + "package/2006/relationships\"><Relationship Id=\"rId1\" Type=\"" + ns + "officeDocument/2006/relationships/officeDocument\" Target=\"xl/workbook.xml\"/></Relationships>");
            Part("xl/_rels/workbook.xml.rels", "<Relationships xmlns=\"" + ns + "package/2006/relationships\"><Relationship Id=\"rId1\" Type=\"" + ns + "officeDocument/2006/relationships/worksheet\" Target=\"worksheets/sheet1.xml\"/><Relationship Id=\"rId2\" Type=\"" + ns + "officeDocument/2006/relationships/styles\" Target=\"styles.xml\"/></Relationships>");
            Part("xl/workbook.xml", "<workbook xmlns=\"" + ns + "spreadsheetml/2006/main\" xmlns:r=\"" + ns + "officeDocument/2006/relationships\"><sheets><sheet name=\"MEXICO PLUS\" sheetId=\"1\" r:id=\"rId1\"/></sheets></workbook>");
            Part("xl/styles.xml", "<styleSheet xmlns=\"" + ns + "spreadsheetml/2006/main\"><fonts count=\"2\"><font><sz val=\"10\"/><name val=\"Segoe UI\"/></font><font><b/><sz val=\"10\"/><color rgb=\"FFFFFFFF\"/><name val=\"Segoe UI\"/></font></fonts><fills count=\"3\"><fill><patternFill patternType=\"none\"/></fill><fill><patternFill patternType=\"gray125\"/></fill><fill><patternFill patternType=\"solid\"><fgColor rgb=\"FF14532D\"/></patternFill></fill></fills><borders count=\"1\"><border/></borders><cellStyleXfs count=\"1\"><xf/></cellStyleXfs><cellXfs count=\"3\"><xf/><xf fontId=\"1\" fillId=\"2\" applyFont=\"1\" applyFill=\"1\"/><xf numFmtId=\"4\" applyNumberFormat=\"1\"/></cellXfs></styleSheet>");

            var x = new StringBuilder("<worksheet xmlns=\"" + ns + "spreadsheetml/2006/main\"><sheetViews><sheetView workbookViewId=\"0\"><pane ySplit=\"1\" topLeftCell=\"A2\" state=\"frozen\"/></sheetView></sheetViews><cols><col min=\"1\" max=\"" + t.Columns.Length + "\" width=\"22\" customWidth=\"1\"/></cols><sheetData>");
            x.Append("<row r=\"1\">");
            for (var c = 0; c < t.Columns.Length; c++) x.Append(Text(c, 1, t.Columns[c], 1));
            x.Append("</row>");
            for (var r = 0; r < t.Rows.Count; r++)
            {
                var n = r + 2;
                x.Append("<row r=\"" + n + "\">");
                for (var c = 0; c < t.Columns.Length; c++)
                {
                    var v = t.Rows[r][c];
                    if (c == t.TotalColumn && t.QuantityColumn >= 0 && t.PriceColumn >= 0)
                        x.Append("<c r=\"" + Name(c) + n + "\" s=\"2\"><f>" + Name(t.QuantityColumn) + n + "*" + Name(t.PriceColumn) + n + "</f></c>");
                    else if (v is double || v is int || v is long)
                        x.Append("<c r=\"" + Name(c) + n + "\" s=\"2\"><v>" + Convert.ToString(v, CultureInfo.InvariantCulture) + "</v></c>");
                    else x.Append(Text(c, n, ReportTable.Format(v), 0));
                }
                x.Append("</row>");
            }
            if (t.TotalColumn >= 0 && t.Rows.Count > 0)
            {
                var n = t.Rows.Count + 2;
                x.Append("<row r=\"" + n + "\">" + Text(0, n, "TOTAL", 0) + "<c r=\"" + Name(t.TotalColumn) + n + "\" s=\"2\"><f>SUM(" +
                         Name(t.TotalColumn) + "2:" + Name(t.TotalColumn) + (n - 1) + ")</f></c></row>");
            }
            Part("xl/worksheets/sheet1.xml", x.Append("</sheetData></worksheet>").ToString());
        }

        public static string Name(int column) => GridPlanner.Letters(column);

        private static string Text(int c, int row, string value, int style)
        {
            var clean = new string(value.Where(ch => ch >= ' ' || ch == '\t').ToArray());
            return "<c r=\"" + Name(c) + row + "\" t=\"inlineStr\" s=\"" + style + "\"><is><t xml:space=\"preserve\">" +
                   SecurityElement.Escape(clean) + "</t></is></c>";
        }
    }

    /// <summary>PDF tabulaire A4 paysage, police Helvetica.</summary>
    public static class PdfTableWriter
    {
        private const int RowsPerPage = 32;

        public static void Write(Stream stream, ReportTable t)
        {
            var pages = Math.Max(1, (t.Rows.Count + RowsPerPage - 1) / RowsPerPage);
            var objects = new List<string>
            {
                "<</Type/Catalog/Pages 2 0 R>>",
                "<</Type/Pages/Count " + pages + "/Kids[" + string.Join(" ", Enumerable.Range(0, pages).Select(p => (5 + 2 * p) + " 0 R")) + "]>>",
                "<</Type/Font/Subtype/Type1/BaseFont/Helvetica/Encoding/WinAnsiEncoding>>",
                "<</Type/Font/Subtype/Type1/BaseFont/Helvetica-Bold/Encoding/WinAnsiEncoding>>"
            };
            var width = 782.0 / t.Columns.Length;
            var max = Math.Max(3, (int)(width / 4.2));
            for (var p = 0; p < pages; p++)
            {
                var s = new StringBuilder();
                s.Append(Line(30, 560, 13, "F2", "MEXICO PLUS : " + t.Title, 120));
                s.Append("0.078 0.325 0.176 rg 30 530 782 18 re f 1 1 1 rg\n");
                for (var c = 0; c < t.Columns.Length; c++) s.Append(Line(33 + c * width, 536, 8, "F2", t.Columns[c], max));
                s.Append("0 0 0 rg\n");
                var y = 516.0;
                foreach (var row in t.Rows.Skip(p * RowsPerPage).Take(RowsPerPage))
                {
                    for (var c = 0; c < row.Length; c++) s.Append(Line(33 + c * width, y, 8, "F1", ReportTable.Format(row[c]), max));
                    y -= 15;
                }
                s.Append(Line(740, 20, 8, "F1", "Page " + (p + 1) + " / " + pages, 30));
                objects.Add("<</Type/Page/Parent 2 0 R/MediaBox[0 0 842 595]/Resources<</Font<</F1 3 0 R/F2 4 0 R>>>>/Contents " + (6 + 2 * p) + " 0 R>>");
                objects.Add("<</Length " + s.Length + ">>stream\n" + s + "endstream");
            }
            var offsets = new List<long>();
            var start = stream.Position;
            void Out(string text) { var b = Latin(text); stream.Write(b, 0, b.Length); }
            Out("%PDF-1.4\n");
            for (var i = 0; i < objects.Count; i++)
            {
                offsets.Add(stream.Position - start);
                Out((i + 1) + " 0 obj\n" + objects[i] + "\nendobj\n");
            }
            var xref = stream.Position - start;
            Out("xref\n0 " + (objects.Count + 1) + "\n0000000000 65535 f \n");
            foreach (var o in offsets) Out(o.ToString("0000000000") + " 00000 n \n");
            Out("trailer\n<</Size " + (objects.Count + 1) + "/Root 1 0 R>>\nstartxref\n" + xref + "\n%%EOF");
        }

        private static string Line(double x, double y, int size, string font, string text, int max)
        {
            var v = text ?? "";
            if (v.Length > max) v = v.Substring(0, max - 1) + ".";
            v = v.Replace("\\", "\\\\").Replace("(", "\\(").Replace(")", "\\)").Replace("\r", " ").Replace("\n", " ");
            return "BT /" + font + " " + size + " Tf " + x.ToString("0.#", CultureInfo.InvariantCulture) + " " +
                   y.ToString("0.#", CultureInfo.InvariantCulture) + " Td (" + v + ") Tj ET\n";
        }

        // Un octet par caractère : Latin-1 plus les quelques signes propres à WinAnsi.
        private static byte[] Latin(string s) => s.Select(c => c == 'œ' ? (byte)0x9C : c == 'Œ' ? (byte)0x8C : c == '€' ? (byte)0x80 :
            c == '\u2019' ? (byte)0x92 : c < 256 ? (byte)c : (byte)'?').ToArray();
    }
}

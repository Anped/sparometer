// SparOmeter til Windows - simpel .xlsx-skriver (Office Open XML) uden eksterne afhængigheder
using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.IO.Compression;
using System.Security;
using System.Text;

namespace SparOmeterWin
{
    public enum XlStyle
    {
        Default = 0, Header = 1, DateTime = 2, Dec1 = 3, Dec3 = 4, Int = 5, Dec2 = 6, Bold = 7, Text = 8
    }

    public class XlCell
    {
        public object Value;
        public XlStyle Style;
        public XlCell(object v, XlStyle s) { Value = v; Style = s; }
    }

    public class XlSheet
    {
        public string Name;
        public List<List<XlCell>> Rows = new List<List<XlCell>>();
        public double[] ColumnWidths;
        public bool FreezeHeader;
        public bool AutoFilter;

        public XlSheet(string name) { Name = name; }

        public List<XlCell> AddRow()
        {
            List<XlCell> r = new List<XlCell>();
            Rows.Add(r);
            return r;
        }
    }

    public static class XlsxWriter
    {
        static readonly CultureInfo Inv = CultureInfo.InvariantCulture;
        static readonly DateTime Epoch = new DateTime(1899, 12, 30);

        public static void Save(string path, List<XlSheet> sheets)
        {
            if (File.Exists(path)) File.Delete(path);
            using (FileStream fs = new FileStream(path, FileMode.CreateNew))
            using (ZipArchive zip = new ZipArchive(fs, ZipArchiveMode.Create))
            {
                StringBuilder ct = new StringBuilder();
                ct.Append("<?xml version=\"1.0\" encoding=\"UTF-8\" standalone=\"yes\"?>");
                ct.Append("<Types xmlns=\"http://schemas.openxmlformats.org/package/2006/content-types\">");
                ct.Append("<Default Extension=\"rels\" ContentType=\"application/vnd.openxmlformats-package.relationships+xml\"/>");
                ct.Append("<Default Extension=\"xml\" ContentType=\"application/xml\"/>");
                ct.Append("<Override PartName=\"/xl/workbook.xml\" ContentType=\"application/vnd.openxmlformats-officedocument.spreadsheetml.sheet.main+xml\"/>");
                ct.Append("<Override PartName=\"/xl/styles.xml\" ContentType=\"application/vnd.openxmlformats-officedocument.spreadsheetml.styles+xml\"/>");
                for (int i = 0; i < sheets.Count; i++)
                    ct.Append("<Override PartName=\"/xl/worksheets/sheet" + (i + 1) + ".xml\" ContentType=\"application/vnd.openxmlformats-officedocument.spreadsheetml.worksheet+xml\"/>");
                ct.Append("</Types>");
                Add(zip, "[Content_Types].xml", ct.ToString());

                Add(zip, "_rels/.rels",
                    "<?xml version=\"1.0\" encoding=\"UTF-8\" standalone=\"yes\"?>" +
                    "<Relationships xmlns=\"http://schemas.openxmlformats.org/package/2006/relationships\">" +
                    "<Relationship Id=\"rId1\" Type=\"http://schemas.openxmlformats.org/officeDocument/2006/relationships/officeDocument\" Target=\"xl/workbook.xml\"/>" +
                    "</Relationships>");

                StringBuilder wb = new StringBuilder();
                wb.Append("<?xml version=\"1.0\" encoding=\"UTF-8\" standalone=\"yes\"?>");
                wb.Append("<workbook xmlns=\"http://schemas.openxmlformats.org/spreadsheetml/2006/main\" xmlns:r=\"http://schemas.openxmlformats.org/officeDocument/2006/relationships\"><sheets>");
                for (int i = 0; i < sheets.Count; i++)
                    wb.Append("<sheet name=\"" + Esc(sheets[i].Name) + "\" sheetId=\"" + (i + 1) + "\" r:id=\"rId" + (i + 1) + "\"/>");
                wb.Append("</sheets>");
                bool anyFilter = false;
                for (int i = 0; i < sheets.Count; i++) if (sheets[i].AutoFilter && sheets[i].Rows.Count > 0) anyFilter = true;
                if (anyFilter)
                {
                    wb.Append("<definedNames>");
                    for (int i = 0; i < sheets.Count; i++)
                        if (sheets[i].AutoFilter && sheets[i].Rows.Count > 0)
                            wb.Append("<definedName name=\"_xlnm._FilterDatabase\" localSheetId=\"" + i + "\" hidden=\"1\">'" +
                                Esc(sheets[i].Name.Replace("'", "''")) + "'!" + FilterRange(sheets[i], true) + "</definedName>");
                    wb.Append("</definedNames>");
                }
                wb.Append("</workbook>");
                Add(zip, "xl/workbook.xml", wb.ToString());

                StringBuilder rels = new StringBuilder();
                rels.Append("<?xml version=\"1.0\" encoding=\"UTF-8\" standalone=\"yes\"?>");
                rels.Append("<Relationships xmlns=\"http://schemas.openxmlformats.org/package/2006/relationships\">");
                for (int i = 0; i < sheets.Count; i++)
                    rels.Append("<Relationship Id=\"rId" + (i + 1) + "\" Type=\"http://schemas.openxmlformats.org/officeDocument/2006/relationships/worksheet\" Target=\"worksheets/sheet" + (i + 1) + ".xml\"/>");
                rels.Append("<Relationship Id=\"rId" + (sheets.Count + 1) + "\" Type=\"http://schemas.openxmlformats.org/officeDocument/2006/relationships/styles\" Target=\"styles.xml\"/>");
                rels.Append("</Relationships>");
                Add(zip, "xl/_rels/workbook.xml.rels", rels.ToString());

                Add(zip, "xl/styles.xml", Styles());

                for (int i = 0; i < sheets.Count; i++)
                    Add(zip, "xl/worksheets/sheet" + (i + 1) + ".xml", Sheet(sheets[i]));
            }
        }

        static string Styles()
        {
            return "<?xml version=\"1.0\" encoding=\"UTF-8\" standalone=\"yes\"?>" +
                "<styleSheet xmlns=\"http://schemas.openxmlformats.org/spreadsheetml/2006/main\">" +
                "<numFmts count=\"4\">" +
                "<numFmt numFmtId=\"164\" formatCode=\"dd-mm-yyyy hh:mm\"/>" +
                "<numFmt numFmtId=\"165\" formatCode=\"0.0\"/>" +
                "<numFmt numFmtId=\"166\" formatCode=\"0.000\"/>" +
                "<numFmt numFmtId=\"167\" formatCode=\"0.00\"/>" +
                "</numFmts>" +
                "<fonts count=\"2\">" +
                "<font><sz val=\"11\"/><name val=\"Calibri\"/><family val=\"2\"/></font>" +
                "<font><b/><sz val=\"11\"/><name val=\"Calibri\"/><family val=\"2\"/></font>" +
                "</fonts>" +
                "<fills count=\"3\">" +
                "<fill><patternFill patternType=\"none\"/></fill>" +
                "<fill><patternFill patternType=\"gray125\"/></fill>" +
                "<fill><patternFill patternType=\"solid\"><fgColor rgb=\"FFDDEBF7\"/><bgColor indexed=\"64\"/></patternFill></fill>" +
                "</fills>" +
                "<borders count=\"2\">" +
                "<border><left/><right/><top/><bottom/><diagonal/></border>" +
                "<border><left/><right/><top/><bottom style=\"thin\"><color rgb=\"FF5B9BD5\"/></bottom><diagonal/></border>" +
                "</borders>" +
                "<cellStyleXfs count=\"1\"><xf numFmtId=\"0\" fontId=\"0\" fillId=\"0\" borderId=\"0\"/></cellStyleXfs>" +
                "<cellXfs count=\"9\">" +
                "<xf numFmtId=\"0\" fontId=\"0\" fillId=\"0\" borderId=\"0\" xfId=\"0\"/>" +                                                  // 0 default
                "<xf numFmtId=\"0\" fontId=\"1\" fillId=\"2\" borderId=\"1\" xfId=\"0\" applyFont=\"1\" applyFill=\"1\" applyBorder=\"1\" applyAlignment=\"1\"><alignment wrapText=\"1\" vertical=\"center\"/></xf>" + // 1 header
                "<xf numFmtId=\"164\" fontId=\"0\" fillId=\"0\" borderId=\"0\" xfId=\"0\" applyNumberFormat=\"1\"/>" +                       // 2 datetime
                "<xf numFmtId=\"165\" fontId=\"0\" fillId=\"0\" borderId=\"0\" xfId=\"0\" applyNumberFormat=\"1\"/>" +                       // 3 0.0
                "<xf numFmtId=\"166\" fontId=\"0\" fillId=\"0\" borderId=\"0\" xfId=\"0\" applyNumberFormat=\"1\"/>" +                       // 4 0.000
                "<xf numFmtId=\"1\" fontId=\"0\" fillId=\"0\" borderId=\"0\" xfId=\"0\" applyNumberFormat=\"1\"/>" +                         // 5 0
                "<xf numFmtId=\"167\" fontId=\"0\" fillId=\"0\" borderId=\"0\" xfId=\"0\" applyNumberFormat=\"1\"/>" +                       // 6 0.00
                "<xf numFmtId=\"0\" fontId=\"1\" fillId=\"0\" borderId=\"0\" xfId=\"0\" applyFont=\"1\"/>" +                                 // 7 bold
                "<xf numFmtId=\"49\" fontId=\"0\" fillId=\"0\" borderId=\"0\" xfId=\"0\" applyNumberFormat=\"1\"/>" +                        // 8 text
                "</cellXfs>" +
                "<cellStyles count=\"1\"><cellStyle name=\"Normal\" xfId=\"0\" builtinId=\"0\"/></cellStyles>" +
                "</styleSheet>";
        }

        static string Sheet(XlSheet sh)
        {
            StringBuilder sb = new StringBuilder();
            sb.Append("<?xml version=\"1.0\" encoding=\"UTF-8\" standalone=\"yes\"?>");
            sb.Append("<worksheet xmlns=\"http://schemas.openxmlformats.org/spreadsheetml/2006/main\" xmlns:r=\"http://schemas.openxmlformats.org/officeDocument/2006/relationships\">");
            if (sh.FreezeHeader)
                sb.Append("<sheetViews><sheetView workbookViewId=\"0\"><pane ySplit=\"1\" topLeftCell=\"A2\" activePane=\"bottomLeft\" state=\"frozen\"/>" +
                          "<selection pane=\"bottomLeft\" activeCell=\"A2\" sqref=\"A2\"/></sheetView></sheetViews>");
            else
                sb.Append("<sheetViews><sheetView workbookViewId=\"0\"/></sheetViews>");
            sb.Append("<sheetFormatPr defaultRowHeight=\"15\"/>");
            if (sh.ColumnWidths != null && sh.ColumnWidths.Length > 0)
            {
                sb.Append("<cols>");
                for (int c = 0; c < sh.ColumnWidths.Length; c++)
                    sb.Append("<col min=\"" + (c + 1) + "\" max=\"" + (c + 1) + "\" width=\"" + sh.ColumnWidths[c].ToString(Inv) + "\" customWidth=\"1\"/>");
                sb.Append("</cols>");
            }
            sb.Append("<sheetData>");
            for (int r = 0; r < sh.Rows.Count; r++)
            {
                List<XlCell> row = sh.Rows[r];
                sb.Append("<row r=\"" + (r + 1) + "\"");
                if (r == 0 && sh.FreezeHeader) sb.Append(" ht=\"32\" customHeight=\"1\"");
                sb.Append(">");
                for (int c = 0; c < row.Count; c++)
                {
                    XlCell cell = row[c];
                    if (cell == null || cell.Value == null) continue;
                    string refName = ColName(c) + (r + 1);
                    int s = (int)cell.Style;
                    object v = cell.Value;
                    if (v is DateTime)
                    {
                        double serial = (((DateTime)v) - Epoch).TotalDays;
                        sb.Append("<c r=\"" + refName + "\" s=\"" + s + "\"><v>" + serial.ToString("R", Inv) + "</v></c>");
                    }
                    else if (v is double || v is int || v is long || v is float || v is decimal)
                    {
                        double d = Convert.ToDouble(v, Inv);
                        if (double.IsNaN(d) || double.IsInfinity(d)) continue;
                        sb.Append("<c r=\"" + refName + "\" s=\"" + s + "\"><v>" + d.ToString("R", Inv) + "</v></c>");
                    }
                    else
                    {
                        sb.Append("<c r=\"" + refName + "\" s=\"" + s + "\" t=\"inlineStr\"><is><t xml:space=\"preserve\">" +
                            Esc(Convert.ToString(v, Inv)) + "</t></is></c>");
                    }
                }
                sb.Append("</row>");
            }
            sb.Append("</sheetData>");
            if (sh.AutoFilter && sh.Rows.Count > 0)
                sb.Append("<autoFilter ref=\"" + FilterRange(sh, false) + "\"/>");
            sb.Append("<pageMargins left=\"0.7\" right=\"0.7\" top=\"0.75\" bottom=\"0.75\" header=\"0.3\" footer=\"0.3\"/>");
            sb.Append("</worksheet>");
            return sb.ToString();
        }

        static string FilterRange(XlSheet sh, bool absolute)
        {
            int cols = sh.Rows[0].Count;
            string d = absolute ? "$" : "";
            return d + "A" + d + "1:" + d + ColName(cols - 1) + d + Math.Max(1, sh.Rows.Count);
        }

        static string ColName(int index)
        {
            string s = "";
            index++;
            while (index > 0)
            {
                int m = (index - 1) % 26;
                s = (char)('A' + m) + s;
                index = (index - 1) / 26;
            }
            return s;
        }

        static string Esc(string s)
        {
            StringBuilder sb = new StringBuilder();
            foreach (char ch in s)
            {
                if (ch < 0x20 && ch != '\t' && ch != '\n' && ch != '\r') continue; // ugyldige XML-tegn
                sb.Append(ch);
            }
            return SecurityElement.Escape(sb.ToString());
        }

        static void Add(ZipArchive zip, string name, string content)
        {
            ZipArchiveEntry e = zip.CreateEntry(name, CompressionLevel.Optimal);
            using (Stream st = e.Open())
            {
                byte[] b = new UTF8Encoding(false).GetBytes(content);
                st.Write(b, 0, b.Length);
            }
        }
    }
}

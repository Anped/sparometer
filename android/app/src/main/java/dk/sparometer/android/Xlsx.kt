package dk.sparometer.android

// Simpel .xlsx-skriver (Office Open XML) uden eksterne afhængigheder.

import java.io.OutputStream
import java.time.LocalDateTime
import java.time.temporal.ChronoUnit
import java.util.zip.ZipEntry
import java.util.zip.ZipOutputStream

enum class XlStyle(val id: Int) { DEFAULT(0), HEADER(1), DATETIME(2), DEC1(3), DEC3(4), INT(5), DEC2(6), BOLD(7) }

class XlCell(val value: Any?, val style: XlStyle = XlStyle.DEFAULT)

class XlSheet(val name: String) {
    val rows = mutableListOf<MutableList<XlCell>>()
    var columnWidths: DoubleArray? = null
    var freezeHeader = false
    var autoFilter = false
    fun addRow(): MutableList<XlCell> = mutableListOf<XlCell>().also { rows.add(it) }
}

object XlsxWriter {
    private val epoch = LocalDateTime.of(1899, 12, 30, 0, 0)

    fun write(out: OutputStream, sheets: List<XlSheet>) {
        ZipOutputStream(out).use { zip ->
            fun add(name: String, content: String) {
                zip.putNextEntry(ZipEntry(name))
                zip.write(content.toByteArray(Charsets.UTF_8))
                zip.closeEntry()
            }
            val ct = StringBuilder()
            ct.append("<?xml version=\"1.0\" encoding=\"UTF-8\" standalone=\"yes\"?>")
            ct.append("<Types xmlns=\"http://schemas.openxmlformats.org/package/2006/content-types\">")
            ct.append("<Default Extension=\"rels\" ContentType=\"application/vnd.openxmlformats-package.relationships+xml\"/>")
            ct.append("<Default Extension=\"xml\" ContentType=\"application/xml\"/>")
            ct.append("<Override PartName=\"/xl/workbook.xml\" ContentType=\"application/vnd.openxmlformats-officedocument.spreadsheetml.sheet.main+xml\"/>")
            ct.append("<Override PartName=\"/xl/styles.xml\" ContentType=\"application/vnd.openxmlformats-officedocument.spreadsheetml.styles+xml\"/>")
            sheets.indices.forEach {
                ct.append("<Override PartName=\"/xl/worksheets/sheet${it + 1}.xml\" ContentType=\"application/vnd.openxmlformats-officedocument.spreadsheetml.worksheet+xml\"/>")
            }
            ct.append("</Types>")
            add("[Content_Types].xml", ct.toString())

            add("_rels/.rels",
                "<?xml version=\"1.0\" encoding=\"UTF-8\" standalone=\"yes\"?>" +
                    "<Relationships xmlns=\"http://schemas.openxmlformats.org/package/2006/relationships\">" +
                    "<Relationship Id=\"rId1\" Type=\"http://schemas.openxmlformats.org/officeDocument/2006/relationships/officeDocument\" Target=\"xl/workbook.xml\"/>" +
                    "</Relationships>")

            val wb = StringBuilder()
            wb.append("<?xml version=\"1.0\" encoding=\"UTF-8\" standalone=\"yes\"?>")
            wb.append("<workbook xmlns=\"http://schemas.openxmlformats.org/spreadsheetml/2006/main\" xmlns:r=\"http://schemas.openxmlformats.org/officeDocument/2006/relationships\"><sheets>")
            sheets.forEachIndexed { i, s -> wb.append("<sheet name=\"${esc(s.name)}\" sheetId=\"${i + 1}\" r:id=\"rId${i + 1}\"/>") }
            wb.append("</sheets>")
            val filtered = sheets.withIndex().filter { it.value.autoFilter && it.value.rows.isNotEmpty() }
            if (filtered.isNotEmpty()) {
                wb.append("<definedNames>")
                filtered.forEach { (i, s) ->
                    wb.append("<definedName name=\"_xlnm._FilterDatabase\" localSheetId=\"$i\" hidden=\"1\">'${esc(s.name.replace("'", "''"))}'!${range(s, true)}</definedName>")
                }
                wb.append("</definedNames>")
            }
            wb.append("</workbook>")
            add("xl/workbook.xml", wb.toString())

            val rels = StringBuilder()
            rels.append("<?xml version=\"1.0\" encoding=\"UTF-8\" standalone=\"yes\"?>")
            rels.append("<Relationships xmlns=\"http://schemas.openxmlformats.org/package/2006/relationships\">")
            sheets.indices.forEach {
                rels.append("<Relationship Id=\"rId${it + 1}\" Type=\"http://schemas.openxmlformats.org/officeDocument/2006/relationships/worksheet\" Target=\"worksheets/sheet${it + 1}.xml\"/>")
            }
            rels.append("<Relationship Id=\"rId${sheets.size + 1}\" Type=\"http://schemas.openxmlformats.org/officeDocument/2006/relationships/styles\" Target=\"styles.xml\"/>")
            rels.append("</Relationships>")
            add("xl/_rels/workbook.xml.rels", rels.toString())
            add("xl/styles.xml", STYLES)
            sheets.forEachIndexed { i, s -> add("xl/worksheets/sheet${i + 1}.xml", sheetXml(s)) }
        }
    }

    private const val STYLES =
        "<?xml version=\"1.0\" encoding=\"UTF-8\" standalone=\"yes\"?>" +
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
            "<cellXfs count=\"8\">" +
            "<xf numFmtId=\"0\" fontId=\"0\" fillId=\"0\" borderId=\"0\" xfId=\"0\"/>" +
            "<xf numFmtId=\"0\" fontId=\"1\" fillId=\"2\" borderId=\"1\" xfId=\"0\" applyFont=\"1\" applyFill=\"1\" applyBorder=\"1\" applyAlignment=\"1\"><alignment wrapText=\"1\" vertical=\"center\"/></xf>" +
            "<xf numFmtId=\"164\" fontId=\"0\" fillId=\"0\" borderId=\"0\" xfId=\"0\" applyNumberFormat=\"1\"/>" +
            "<xf numFmtId=\"165\" fontId=\"0\" fillId=\"0\" borderId=\"0\" xfId=\"0\" applyNumberFormat=\"1\"/>" +
            "<xf numFmtId=\"166\" fontId=\"0\" fillId=\"0\" borderId=\"0\" xfId=\"0\" applyNumberFormat=\"1\"/>" +
            "<xf numFmtId=\"1\" fontId=\"0\" fillId=\"0\" borderId=\"0\" xfId=\"0\" applyNumberFormat=\"1\"/>" +
            "<xf numFmtId=\"167\" fontId=\"0\" fillId=\"0\" borderId=\"0\" xfId=\"0\" applyNumberFormat=\"1\"/>" +
            "<xf numFmtId=\"0\" fontId=\"1\" fillId=\"0\" borderId=\"0\" xfId=\"0\" applyFont=\"1\"/>" +
            "</cellXfs>" +
            "<cellStyles count=\"1\"><cellStyle name=\"Normal\" xfId=\"0\" builtinId=\"0\"/></cellStyles>" +
            "</styleSheet>"

    private fun sheetXml(sh: XlSheet): String {
        val sb = StringBuilder()
        sb.append("<?xml version=\"1.0\" encoding=\"UTF-8\" standalone=\"yes\"?>")
        sb.append("<worksheet xmlns=\"http://schemas.openxmlformats.org/spreadsheetml/2006/main\" xmlns:r=\"http://schemas.openxmlformats.org/officeDocument/2006/relationships\">")
        if (sh.freezeHeader)
            sb.append("<sheetViews><sheetView workbookViewId=\"0\"><pane ySplit=\"1\" topLeftCell=\"A2\" activePane=\"bottomLeft\" state=\"frozen\"/><selection pane=\"bottomLeft\" activeCell=\"A2\" sqref=\"A2\"/></sheetView></sheetViews>")
        else sb.append("<sheetViews><sheetView workbookViewId=\"0\"/></sheetViews>")
        sb.append("<sheetFormatPr defaultRowHeight=\"15\"/>")
        sh.columnWidths?.let { w ->
            sb.append("<cols>")
            w.forEachIndexed { c, v -> sb.append("<col min=\"${c + 1}\" max=\"${c + 1}\" width=\"$v\" customWidth=\"1\"/>") }
            sb.append("</cols>")
        }
        sb.append("<sheetData>")
        sh.rows.forEachIndexed { r, row ->
            sb.append("<row r=\"${r + 1}\"")
            if (r == 0 && sh.freezeHeader) sb.append(" ht=\"32\" customHeight=\"1\"")
            sb.append(">")
            row.forEachIndexed { c, cell ->
                val v = cell.value ?: return@forEachIndexed
                val ref = col(c) + (r + 1)
                val s = cell.style.id
                when (v) {
                    is LocalDateTime -> {
                        val serial = ChronoUnit.MILLIS.between(epoch, v) / 86_400_000.0
                        sb.append("<c r=\"$ref\" s=\"$s\"><v>$serial</v></c>")
                    }
                    is Number -> {
                        val d = v.toDouble()
                        if (!d.isNaN() && !d.isInfinite()) sb.append("<c r=\"$ref\" s=\"$s\"><v>$d</v></c>")
                    }
                    else -> sb.append("<c r=\"$ref\" s=\"$s\" t=\"inlineStr\"><is><t xml:space=\"preserve\">${esc(v.toString())}</t></is></c>")
                }
            }
            sb.append("</row>")
        }
        sb.append("</sheetData>")
        if (sh.autoFilter && sh.rows.isNotEmpty()) sb.append("<autoFilter ref=\"${range(sh, false)}\"/>")
        sb.append("<pageMargins left=\"0.7\" right=\"0.7\" top=\"0.75\" bottom=\"0.75\" header=\"0.3\" footer=\"0.3\"/>")
        sb.append("</worksheet>")
        return sb.toString()
    }

    private fun range(sh: XlSheet, absolute: Boolean): String {
        val d = if (absolute) "$" else ""
        return "${d}A${d}1:$d${col(sh.rows[0].size - 1)}$d${maxOf(1, sh.rows.size)}"
    }

    private fun col(index: Int): String {
        var i = index + 1
        var s = ""
        while (i > 0) {
            val m = (i - 1) % 26
            s = ('A' + m).toString() + s
            i = (i - 1) / 26
        }
        return s
    }

    private fun esc(s: String): String {
        val sb = StringBuilder()
        for (ch in s) {
            if (ch.code < 0x20 && ch != '\t' && ch != '\n' && ch != '\r') continue
            when (ch) {
                '&' -> sb.append("&amp;"); '<' -> sb.append("&lt;"); '>' -> sb.append("&gt;")
                '"' -> sb.append("&quot;"); '\'' -> sb.append("&apos;")
                else -> sb.append(ch)
            }
        }
        return sb.toString()
    }
}

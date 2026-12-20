from reportlab.lib.pagesizes import A4
from reportlab.lib.units import mm
from reportlab.lib import colors
from reportlab.lib.styles import ParagraphStyle
from reportlab.lib.enums import TA_LEFT
from reportlab.pdfbase import pdfmetrics
from reportlab.pdfbase.ttfonts import TTFont
from reportlab.platypus import (BaseDocTemplate, PageTemplate, Frame, Paragraph, Spacer, Table,
                                TableStyle, Image, KeepTogether, PageBreak, Preformatted)

D = "/usr/share/fonts/truetype/dejavu/"
pdfmetrics.registerFont(TTFont("Sans", D + "DejaVuSans.ttf"))
pdfmetrics.registerFont(TTFont("Sans-Bold", D + "DejaVuSans-Bold.ttf"))
pdfmetrics.registerFont(TTFont("Sans-It", D + "DejaVuSans-Oblique.ttf"))
pdfmetrics.registerFont(TTFont("Mono", D + "DejaVuSansMono.ttf"))
from reportlab.pdfbase.pdfmetrics import registerFontFamily
registerFontFamily("Sans", normal="Sans", bold="Sans-Bold", italic="Sans-It", boldItalic="Sans-Bold")

BLUE = colors.HexColor("#0B5CAD")
DARK = colors.HexColor("#1F2933")
GREY = colors.HexColor("#5F6B7A")
LIGHT = colors.HexColor("#EEF3F8")
LINE = colors.HexColor("#C9D3DE")
WARN = colors.HexColor("#FFF4E0")
WARNLINE = colors.HexColor("#E0A040")

S = {
    "title": ParagraphStyle("title", fontName="Sans-Bold", fontSize=26, leading=32, textColor=DARK),
    "subtitle": ParagraphStyle("subtitle", fontName="Sans", fontSize=13, leading=18, textColor=GREY),
    "h1": ParagraphStyle("h1", fontName="Sans-Bold", fontSize=16, leading=21, textColor=BLUE, spaceBefore=14, spaceAfter=6, keepWithNext=1),
    "h2": ParagraphStyle("h2", fontName="Sans-Bold", fontSize=12.5, leading=17, textColor=DARK, spaceBefore=10, spaceAfter=4, keepWithNext=1),
    "body": ParagraphStyle("body", fontName="Sans", fontSize=10.5, leading=15, textColor=DARK, spaceAfter=6),
    "small": ParagraphStyle("small", fontName="Sans", fontSize=9, leading=12.5, textColor=GREY),
    "cell": ParagraphStyle("cell", fontName="Sans", fontSize=9.5, leading=13, textColor=DARK),
    "cellb": ParagraphStyle("cellb", fontName="Sans-Bold", fontSize=9.5, leading=13, textColor=DARK),
    "cellm": ParagraphStyle("cellm", fontName="Mono", fontSize=8.8, leading=12, textColor=DARK),
    "bullet": ParagraphStyle("bullet", fontName="Sans", fontSize=10.5, leading=15, textColor=DARK, leftIndent=14, bulletIndent=2, spaceAfter=3),
    "caption": ParagraphStyle("caption", fontName="Sans-It", fontSize=9, leading=12, textColor=GREY, spaceBefore=3, spaceAfter=10),
    "code": ParagraphStyle("code", fontName="Mono", fontSize=8.5, leading=11.5, textColor=DARK),
}


def P(t, st="body"):
    return Paragraph(t, S[st])


def bullets(items, st="bullet"):
    return [Paragraph(i, S[st], bulletText="•") for i in items]


def steps(items):
    return [Paragraph(i, S["bullet"], bulletText="%d." % (n + 1)) for n, i in enumerate(items)]


def table(rows, widths, header=True, mono_cols=(), zebra=True):
    data = []
    for r, row in enumerate(rows):
        cells = []
        for c, v in enumerate(row):
            if r == 0 and header:
                cells.append(Paragraph(v, S["cellb"]))
            elif c in mono_cols:
                cells.append(Paragraph(v, S["cellm"]))
            else:
                cells.append(Paragraph(v, S["cell"]))
        data.append(cells)
    t = Table(data, colWidths=widths, repeatRows=1 if header else 0)
    style = [
        ("VALIGN", (0, 0), (-1, -1), "TOP"),
        ("LINEBELOW", (0, 0), (-1, -1), 0.4, LINE),
        ("TOPPADDING", (0, 0), (-1, -1), 4),
        ("BOTTOMPADDING", (0, 0), (-1, -1), 4),
        ("LEFTPADDING", (0, 0), (-1, -1), 5),
        ("RIGHTPADDING", (0, 0), (-1, -1), 5),
    ]
    if header:
        style += [("BACKGROUND", (0, 0), (-1, 0), LIGHT), ("LINEBELOW", (0, 0), (-1, 0), 0.8, BLUE)]
    if zebra:
        for i in range(2 if header else 1, len(rows), 2):
            style.append(("BACKGROUND", (0, i), (-1, i), colors.HexColor("#F8FAFC")))
    t.setStyle(TableStyle(style))
    return t


def box(flowables, kind="info", width=170 * mm):
    bg, line = (LIGHT, BLUE) if kind == "info" else (WARN, WARNLINE)
    t = Table([[flowables]], colWidths=[width])
    t.setStyle(TableStyle([
        ("BACKGROUND", (0, 0), (-1, -1), bg),
        ("LINEBEFORE", (0, 0), (0, -1), 3, line),
        ("LEFTPADDING", (0, 0), (-1, -1), 10), ("RIGHTPADDING", (0, 0), (-1, -1), 10),
        ("TOPPADDING", (0, 0), (-1, -1), 7), ("BOTTOMPADDING", (0, 0), (-1, -1), 5),
    ]))
    return t


def codeblock(text, width=170 * mm):
    pre = Preformatted(text, S["code"])
    t = Table([[pre]], colWidths=[width])
    t.setStyle(TableStyle([
        ("BACKGROUND", (0, 0), (-1, -1), colors.HexColor("#F4F6F8")),
        ("BOX", (0, 0), (-1, -1), 0.5, LINE),
        ("LEFTPADDING", (0, 0), (-1, -1), 8), ("TOPPADDING", (0, 0), (-1, -1), 6), ("BOTTOMPADDING", (0, 0), (-1, -1), 6),
    ]))
    return t


def picture(path, width_mm, caption=None):
    from PIL import Image as PI
    w, h = PI.open(path).size
    img = Image(path, width=width_mm * mm, height=width_mm * mm * h / w)
    img.hAlign = "CENTER"
    t = Table([[img]], colWidths=[width_mm * mm + 2])
    t.setStyle(TableStyle([("BOX", (0, 0), (-1, -1), 0.5, LINE), ("LEFTPADDING", (0, 0), (-1, -1), 0),
                           ("RIGHTPADDING", (0, 0), (-1, -1), 0), ("TOPPADDING", (0, 0), (-1, -1), 0), ("BOTTOMPADDING", (0, 0), (-1, -1), 0)]))
    out = [t]
    if caption:
        out.append(Paragraph(caption, S["caption"]))
    return KeepTogether(out)


def build(path, story, title, footer_text):
    def on_page(c, doc):
        c.saveState()
        if doc.page > 1:
            c.setFont("Sans", 8.5)
            c.setFillColor(GREY)
            c.drawString(20 * mm, 12 * mm, footer_text)
            c.drawRightString(190 * mm, 12 * mm, "Side %d" % doc.page)
            c.setStrokeColor(LINE)
            c.setLineWidth(0.5)
            c.line(20 * mm, 16 * mm, 190 * mm, 16 * mm)
        else:
            c.setFillColor(BLUE)
            c.rect(0, A4[1] - 12 * mm, A4[0], 12 * mm, stroke=0, fill=1)
        c.restoreState()

    doc = BaseDocTemplate(path, pagesize=A4, leftMargin=20 * mm, rightMargin=20 * mm, topMargin=20 * mm,
                          bottomMargin=22 * mm, title=title, author="SparOmeter til Windows")
    frame = Frame(doc.leftMargin, doc.bottomMargin, doc.width, doc.height, id="f")
    doc.addPageTemplates([PageTemplate(id="p", frames=[frame], onPage=on_page)])
    doc.build(story)

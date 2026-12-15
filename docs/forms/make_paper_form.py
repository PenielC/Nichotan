"""Adds the consent page to the Nichotan paper application form, and makes the consent page on its own.

Run it whenever Declaration.ConsentText or Declaration.CurrentVersion changes in
backend/src/Nichotan.Domain/Applications/ApplicationForm.cs, so the printed form matches what students sign online.
Update the date in FOOT first. Needs: pip install pypdf reportlab

From the repository root:
    git show 5683313:nichotan_application_form.pdf > original-form.pdf   # the 2020 form, without the consent page
    python docs/forms/make_paper_form.py backend/src/Nichotan.Domain/Applications/ApplicationForm.cs original-form.pdf \
        frontend/public/forms/nichotan-application-form.pdf frontend/public/forms/nichotan-consent-page.pdf
    cp frontend/public/forms/nichotan-application-form.pdf nichotan_application_form.pdf
"""
import io, re, sys
from pypdf import PdfReader, PdfWriter
from reportlab.pdfgen import canvas
from reportlab.lib.pagesizes import letter
from reportlab.pdfbase.pdfmetrics import stringWidth

cs, src, out_form, out_consent = sys.argv[1:5]
code = open(cs, encoding='utf-8').read()
version = re.search(r'CurrentVersion = "(\d+)"', code.split('class Declaration')[1]).group(1)
block = re.search(r'ConsentText =(.*?);', code, re.S).group(1)
consent = ''.join(re.findall(r'"((?:[^"\\]|\\.)*)"', block)).replace('\\"', '"')
sentences = [s.strip() for s in re.split(r'(?<=\.)\s+(?=[A-Z])', consent) if s.strip()]

W, H = letter
L, R = 48, W - 48
FOOT = f'Declaration and consent version {version} · 15 December 2026 · Nicho Tan Consulting, 59 Van Praagh, Milton Park, Harare · enquiries@nichotan.com'


def wrap(text, font, size, width):
    lines, line = [], ''
    for word in text.split():
        trial = f'{line} {word}'.strip()
        if stringWidth(trial, font, size) <= width:
            line = trial
        else:
            lines.append(line); line = word
    return lines + [line]


def section(c, y, title):
    c.setLineWidth(2); c.line(L, y + 16, R, y + 16)
    c.setFont('Helvetica', 11); c.drawString(L, y, title)
    c.line(L, y - 6, R, y - 6)
    return y - 30


def field(c, x, y, width, label):
    c.setLineWidth(0.6); c.line(x, y, x + width, y)
    c.setFont('Helvetica-Oblique', 8); c.drawString(x, y - 11, label)


def box(c, x, y):
    c.setLineWidth(1.4); c.rect(x, y, 9, 9)


def consent_page(standalone=False):
    buf = io.BytesIO()
    c = canvas.Canvas(buf, pagesize=letter)
    c.setTitle('Nichotan consent to collect and use personal information')
    y = H - 60
    y = section(c, y, 'CONSENT TO COLLECT AND USE PERSONAL INFORMATION')
    c.setFont('Helvetica', 8.5)
    intro = ('For students who signed an earlier Nichotan application form. Keep this page with that form.' if standalone
             else 'Please read each statement. Tick the box and sign below to agree. This is separate from the declaration on page 2.')
    c.drawString(L, y, intro)
    y -= 24
    for s in sentences:
        c.setFont('Helvetica', 9.5)
        lines = wrap(s, 'Helvetica', 9.5, R - L - 16)
        c.circle(L + 4, y + 3, 1.6, fill=1)
        for ln in lines:
            c.drawString(L + 14, y, ln); y -= 13
        y -= 6
    y -= 8
    box(c, L, y - 1)
    c.setFont('Helvetica-Bold', 10)
    c.drawString(L + 16, y, 'I have read the statements above and I give my consent.')
    y -= 46
    field(c, L, y, 230, 'Full name of applicant (print)')
    field(c, L + 250, y, R - L - 250, 'Signature of applicant')
    y -= 40
    field(c, L, y, 120, 'Date (dd/mm/yyyy)')
    y -= 44
    y = section(c, y, 'PARENT OR GUARDIAN (ONLY IF THE APPLICANT IS UNDER 18)')
    c.setFont('Helvetica', 9.5)
    for ln in wrap('I am the parent or guardian of the applicant named above. I have read the statements above and I agree to them on the applicant’s behalf.', 'Helvetica', 9.5, R - L):
        c.drawString(L, y, ln); y -= 13
    y -= 34
    field(c, L, y, 230, 'Full name of parent or guardian (print)')
    field(c, L + 250, y, 130, 'Relationship to applicant')
    field(c, L + 400, y, R - L - 400, 'Phone or email')
    y -= 40
    field(c, L, y, 230, 'Signature of parent or guardian')
    field(c, L + 250, y, 120, 'Date (dd/mm/yyyy)')
    c.setFont('Helvetica', 7); c.drawCentredString(W / 2, 30, FOOT)
    c.save()
    return PdfReader(io.BytesIO(buf.getvalue())).pages[0]


def page2_overlay():
    buf = io.BytesIO()
    c = canvas.Canvas(buf, pagesize=letter)
    c.setFont('Helvetica-Bold', 8.5)
    c.drawString(L, 352, 'Please also read, tick and sign the consent to collect and use personal information on page 3.')
    c.setFont('Helvetica', 7); c.drawCentredString(W / 2, 30, FOOT)
    c.save()
    return PdfReader(io.BytesIO(buf.getvalue())).pages[0]


page3 = consent_page()
form = PdfWriter(clone_from=PdfReader(src))
form.pages[1].merge_page(page2_overlay())
form.add_page(page3)
form.add_metadata({'/Title': f'Nichotan application form (declaration and consent version {version})'})
with open(out_form, 'wb') as f: form.write(f)

single = PdfWriter(); single.add_page(consent_page(standalone=True))
single.add_metadata({'/Title': f'Nichotan consent page (version {version})'})
with open(out_consent, 'wb') as f: single.write(f)
print('version', version, '| sentences', len(sentences))

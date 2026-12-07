"""Build the bilingual, synthetic PDF and Dinter presentations from the same rows."""
import argparse
import json
import shutil
import subprocess
from tempfile import TemporaryDirectory
from pathlib import Path
from xml.sax.saxutils import escape

from pypdf import PdfReader
from reportlab.lib import colors
from reportlab.lib.pagesizes import A4
from reportlab.lib.styles import ParagraphStyle
from reportlab.lib.utils import ImageReader
from reportlab.pdfgen import canvas
from reportlab.platypus import Paragraph

HERE = Path(__file__).resolve().parent
BRAND, INK, SOFT, ACCENT = "#153B42", "#142F36", "#F0F6F4", "#147B67"
W, H = A4
COVER = HERE.parent / "ladera/recursos/ladera.png"
CATALOG = [
    ("Daños materiales", "Property damage", [
        ("Obra civil", "Civil works", "Presupuestos y certificaciones de avance", "Budgets and works certificates"),
        ("Instalaciones", "Installations", "Inventario y pruebas de puesta en marcha", "Inventory and commissioning tests"),
        ("Acopios en obra", "Materials on site", "Registro de existencias y custodia", "Stock and custody records"),
        ("Equipos de obra", "Site equipment", "Identificación y control de accesos", "Equipment identification and access records"),
        ("Bienes preexistentes", "Existing property", "Inventario previo y estado inicial", "Pre-works inventory and baseline condition"),
        ("Materiales fuera de obra", "Off-site materials", "Ubicación y trazabilidad de los materiales", "Location and materials traceability"),
        ("Transporte interno", "On-site transport", "Ruta y registro de movimientos", "Route and movement records"),
        ("Trabajos temporales", "Temporary works", "Plan de montaje y revisiones", "Assembly plan and inspections"),
        ("Pruebas de funcionamiento", "Operational testing", "Resultados y secuencia de pruebas", "Test results and sequence"),
    ]),
    ("Riesgos específicos", "Specific risks", [
        ("Incendio", "Fire", "Plan de prevención y permisos de trabajo", "Prevention plan and work permits"),
        ("Inundación", "Flood", "Protecciones y registro meteorológico", "Protection measures and weather records"),
        ("Viento", "Wind", "Anclajes y revisión de elementos expuestos", "Anchoring and inspection of exposed components"),
        ("Robo", "Theft", "Inventario y registro de cierre", "Inventory and lock-up records"),
        ("Vandalismo", "Vandalism", "Fecha, alcance y fotografías del incidente", "Incident date, scope and photographs"),
        ("Error de ejecución", "Workmanship error", "Informe técnico y alcance del daño", "Technical report and extent of damage"),
        ("Daños por agua", "Water damage", "Localización de origen y registro de inspección", "Source location and inspection records"),
        ("Desprendimiento", "Collapse", "Informe de estabilidad y secuencia de obra", "Stability report and works sequence"),
        ("Fenómenos eléctricos", "Electrical events", "Resultados de pruebas y protecciones", "Test results and protective devices"),
    ]),
    ("Gastos adicionales", "Additional expenses", [
        ("Retirada de escombros", "Debris removal", "Medición de residuos y justificantes", "Waste measurements and receipts"),
        ("Honorarios técnicos", "Professional fees", "Desglose de tareas y facturas", "Breakdown of work and invoices"),
        ("Reparación provisional", "Temporary repairs", "Presupuesto y alcance provisional", "Budget and temporary scope"),
        ("Aceleración de trabajos", "Expediting expenses", "Comparación de plazos y costes", "Schedule and cost comparison"),
        ("Salvamento", "Salvage", "Registro de actuaciones y costes", "Action and cost records"),
        ("Reposición documental", "Document replacement", "Inventario de documentos afectados", "Inventory of affected documents"),
        ("Daños a terceros", "Third-party damage", "Descripción del incidente y partes afectadas", "Incident description and affected parties"),
        ("Mantenimiento", "Maintenance", "Calendario y partes de mantenimiento", "Maintenance schedule and records"),
        ("Interrupción de obra", "Construction interruption", "Cronograma de referencia e hitos", "Baseline schedule and milestones"),
    ]),
]

TEXT = {
    "es": {
        "title":"Dossier de coberturas", "subtitle":"Proyecto Marea Norte · Obra civil",
        "synthetic":"Datos sintéticos para demostración. Sin validez contractual.",
        "summary":"Resumen", "explore":"Coberturas", "method":"Criterios",
        "open":"Explorar coberturas", "method_link":"Consultar criterios", "all":"Todos",
        "family":"Familia", "status":"Estado", "coverage":"Cobertura", "limit":"Límite",
        "excess":"Franquicia", "note":"Datos a revisar", "entries":"Coberturas visibles",
        "max":"Límite máximo visible", "included":"Incluida", "optional":"Opcional", "excluded":"Excluida",
        "details":"Ficha de cobertura", "reference":"Referencia",
        "welcome":"El dossier reúne 27 coberturas simuladas en tres familias. Filtra por familia y estado, ordena los importes o selecciona dos coberturas para compararlas.",
        "method_body":"Cada fila es una cobertura independiente. Los importes se expresan en euros. Un cero en las coberturas excluidas identifica la ausencia de importe. El máximo de las filas visibles es un indicador de lectura y no representa un capital asegurado total.",
        "status_body":"Incluida indica que la cobertura figura en la simulación. Opcional requiere una elección. Excluida indica que la simulación no la contempla.",
        "records":"Coberturas del dossier", "example":"Ejemplo de maquetación y consulta con datos inventados.",
    },
    "en": {
        "title":"Coverage dossier", "subtitle":"North Marea Project · Civil works",
        "synthetic":"Synthetic demonstration data. No contractual effect.",
        "summary":"Overview", "explore":"Coverage", "method":"Methodology",
        "open":"Explore coverage", "method_link":"Read the methodology", "all":"All",
        "family":"Family", "status":"Status", "coverage":"Coverage", "limit":"Limit",
        "excess":"Deductible", "note":"Information to review", "entries":"Visible coverage items",
        "max":"Highest visible limit", "included":"Included", "optional":"Optional", "excluded":"Excluded",
        "details":"Coverage record", "reference":"Reference",
        "welcome":"This dossier contains 27 simulated coverage records in three families. Filter by family and status, sort by amount or select two records to compare them.",
        "method_body":"Each row describes a separate coverage item. Figures are in euros. A zero in an excluded coverage indicates that there is no amount. The highest visible limit is a reading aid and does not represent a total insured amount.",
        "status_body":"Included means the item is part of the simulation. Optional requires a selection. Excluded means the simulation omits the item.",
        "records":"Dossier coverage records", "example":"Layout and reading example using fictional data.",
    },
}

def records(language):
    t = TEXT[language]
    index = 0 if language == "es" else 1
    out = []
    for family_es, family_en, items in CATALOG:
        for name_es, name_en, note_es, note_en in items:
            number = len(out) + 1
            status = "excluded" if number % 7 == 0 else "optional" if number % 4 == 0 else "included"
            out.append({"code":f"M-{number:02}", "family":(family_es, family_en)[index],
                        "coverage":(name_es, name_en)[index], "status":t[status],
                        "limit":0 if status == "excluded" else 45000 + 12500 * number,
                        "excess":0 if status == "excluded" else 500 + 250 * (number % 6),
                        "note":(note_es, note_en)[index]})
    return out

def block(text, **style):
    return {"type":"text","text":text,"style":style}

def header(label):
    return {"type":"group","style":{"background":BRAND,"padding":[12,16,12,16],"radius":7},
            "blocks":[block("MAREA NORTE",foreground="#FFFFFF",fontSize=15,fontWeight=700),
                      block(label,foreground="#E4F3EF",fontSize=13)]}

def heading(label, size=28):
    return block(label,foreground=INK,fontSize=size,fontWeight=700)

def target(title, page):
    return {"type":"link","title":title,"page":page,"style":{"background":BRAND,"foreground":"#FFFFFF","padding":[4,8,4,8]}}

def disclosure(title, body):
    return {"type":"section","title":title,"blocks":[block(body,fontSize=15)]}

def manifest(t, rows):
    fields = [{"id":key,"label":t[label],"type":"text"} for key,label in
              [("code","reference"),("family","family"),("coverage","coverage"),("status","status"),("note","note")]]
    fields += [{"id":key,"label":t[key],"type":"number","unit":"EUR"} for key in ("limit","excess")]
    def selector(key, values):
        return {"type":"selector","id":key+"-filter","title":t[key],"options":[{"label":t["all"],"value":None}]+
                [{"label":value,"value":value} for value in dict.fromkeys(values)]}
    table = {"type":"table","id":"coverages","title":t["records"],"dataset":"records",
             "columns":["coverage","family","status","limit","excess"],"details":["code","note"],"sort":True,
             "search":True,"compare":True,"style":{"tableHeaderBackground":"#DFEDEA"},
             "filters":[{"field":key,"selector":key+"-filter"} for key in ("family","status")]}
    pages = [
        {"id":"overview","title":t["summary"],"hideTitle":True,"blocks":[header(t["subtitle"]),heading(t["title"],39),
          block(t["welcome"],fontSize=16),{"type":"image","resource":"recursos/cover.png","text":t["example"]},
          block(t["synthetic"],fontSize=13),target(t["open"],"coverage")]},
        {"id":"coverage","title":t["explore"],"hideTitle":True,"blocks":[header(t["subtitle"]),heading(t["explore"]),
          selector("family",[r["family"] for r in rows]),selector("status",[r["status"] for r in rows]),
          {"type":"metric","title":t["entries"],"id":"count","table":"coverages","operation":"count"},
          {"type":"metric","title":t["max"],"id":"highest","table":"coverages","operation":"max","field":"limit"},
          table,target(t["method_link"],"method")]},
        {"id":"method","title":t["method"],"hideTitle":True,"blocks":[header(t["method"]),heading(t["method"]),
          disclosure(t["max"],t["method_body"]),disclosure(t["status"],t["status_body"]),block(t["synthetic"],fontSize=13)]},
    ]
    return {"format":"interactive-document","version":1,"title":t["title"]+" · "+t["subtitle"],
            "description":t["synthetic"],"pages":pages,"data":{"records":{"fields":fields,"rows":rows}}}

def paragraph(pdf, value, x, top, width, size=13, color=INK):
    style = ParagraphStyle("copy", fontName="Helvetica", fontSize=size, leading=size*1.38, textColor=color)
    content = Paragraph(escape(value), style)
    _, height = content.wrap(width, 300)
    content.drawOn(pdf, x, top-height)
    return top-height

def caption(pdf, value, x, top, size=12, color=INK):
    pdf.setFillColor(color)
    pdf.setFont("Helvetica-Bold",size)
    pdf.drawString(x,top,value)

def frame(pdf, t, title, page):
    pdf.setFillColor(BRAND); pdf.rect(0,H-82,W,82,stroke=0,fill=1)
    caption(pdf,"MAREA NORTE",46,H-45,17,"#FFFFFF")
    caption(pdf,title,46,H-65,10,"#D7EBE6")
    pdf.setStrokeColor("#BCD5CE"); pdf.line(46,57,W-46,57)
    pdf.setFont("Helvetica",9); pdf.setFillColor(INK)
    pdf.drawString(46,40,t["synthetic"])
    pdf.drawRightString(W-46,40,f"{page:02} / 30")

def euro(value, language):
    number = f"{value:,}".replace(",",".") if language == "es" else f"{value:,}"
    return number+" EUR"

def make_pdf(path,t,rows,language):
    pdf=canvas.Canvas(str(path),pagesize=A4,pageCompression=1,invariant=1)
    pdf.setTitle(t["title"]); pdf.setAuthor("Dinter · synthetic demonstration")
    frame(pdf,t,t["subtitle"],1)
    caption(pdf,t["title"],46,H-181,35)
    caption(pdf,t["subtitle"],46,H-219,15,ACCENT)
    paragraph(pdf,t["welcome"],46,H-252,W-92,14)
    width=W-92
    pdf.drawImage(ImageReader(COVER),46,H-508,width,width*620/1520,mask="auto")
    paragraph(pdf,t["example"],46,H-529,width,10)
    pdf.showPage()
    frame(pdf,t,t["summary"],2)
    caption(pdf,t["summary"],46,H-141,27)
    for i,(label,value) in enumerate(((t["entries"],str(len(rows))),(t["max"],euro(max(r["limit"] for r in rows),language)))):
        x=46+i*258
        pdf.setFillColor(SOFT); pdf.roundRect(x,H-252,247,70,7,stroke=0,fill=1)
        caption(pdf,value,x+12,H-216,20,ACCENT); caption(pdf,label,x+12,H-237,11)
    for i,family in enumerate(dict.fromkeys(r["family"] for r in rows)):
        row_y=H-316-i*43
        count=sum(r["family"]==family for r in rows)
        caption(pdf,family,46,row_y,14)
        pdf.drawRightString(W-46,row_y,str(count))
        pdf.setStrokeColor("#D1DFDB"); pdf.line(46,row_y-10,W-46,row_y-10)
    paragraph(pdf,t["welcome"],46,H-480,W-92,13)
    pdf.showPage()
    for i,row in enumerate(rows,3):
        frame(pdf,t,t["details"],i)
        caption(pdf,row["code"]+"  /  "+row["family"],46,H-151,13,ACCENT)
        caption(pdf,row["coverage"],46,H-192,25)
        y=H-269
        for label,value in ((t["reference"],row["code"]),(t["status"],row["status"]),
                            (t["limit"],euro(row["limit"],language)),(t["excess"],euro(row["excess"],language)),
                            (t["note"],row["note"])):
            pdf.setFillColor(SOFT); pdf.roundRect(46,y-17,W-92,53,6,stroke=0,fill=1)
            caption(pdf,label,60,y+16,10,ACCENT)
            paragraph(pdf,value,60,y+9,W-130,13)
            y-=63
        pdf.showPage()
    frame(pdf,t,t["method"],30)
    caption(pdf,t["method"],46,H-141,27)
    y=H-185
    for name,key in (("max","method_body"),("status","status_body")):
        caption(pdf,t[name],46,y,15,ACCENT)
        y=paragraph(pdf,t[key],46,y-16,W-92,13)-38
    pdf.showPage()
    pdf.save()
    verified=PdfReader(path)
    assert len(verified.pages)==30
    assert all(row["code"] in verified.pages[i].extract_text() for i,row in enumerate(rows,2))

def generate(destination, cli):
    for language,t in TEXT.items():
        folder=destination/language
        resources=folder/"recursos"
        resources.mkdir(parents=True,exist_ok=True)
        shutil.copyfile(COVER,resources/"cover.png")
        rows=records(language)
        json_path=folder/"manifest.json"
        json_path.write_text(json.dumps(manifest(t,rows),ensure_ascii=False,indent=2)+"\n",encoding="utf-8")
        name=f"Marea-Norte.{language}"
        pdf=folder/(name+".pdf")
        package=folder/(name+".dinter")
        make_pdf(pdf,t,rows,language)
        with TemporaryDirectory(dir=folder) as temp:
            candidate=Path(temp)/package.name
            subprocess.run(["dotnet",str(cli),"pack",str(json_path),str(candidate)],check=True)
            subprocess.run(["dotnet",str(cli),"validate",str(candidate)],check=True)
            candidate.replace(package)
        print(f"{language}: 30 PDF pages, 3 Dinter views, 27 synthetic coverage items; PDF {pdf.stat().st_size} B, Dinter {package.stat().st_size} B")

if __name__=="__main__":
    parser=argparse.ArgumentParser()
    parser.add_argument("--out",type=Path,default=HERE)
    parser.add_argument("--cli",type=Path,required=True,help="Path to the built Dinter CLI DLL")
    args=parser.parse_args()
    generate(args.out,args.cli.resolve())

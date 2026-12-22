import random, math, pathlib, html
RAIZ=pathlib.Path(__file__).parent; PROY=RAIZ/"project"
INK="#211B08"; PAPEL="#F6E6A0"; PAPEL2="#FBF1C6"; MOST="#E2C566"; SUAVE="#5A4A14"; CLARO="#FBEDB4"; ROJO="#9C1F12"; NARANJA="#9A3B00"; VERDE="#23591E"
COND="'Barlow Condensed','Bahnschrift Condensed','Arial Narrow',sans-serif"; TXT="'Segoe UI','Selawik',system-ui,sans-serif"
def mez(a,b,t):
    a=[int(a[i:i+2],16) for i in (1,3,5)]; b=[int(b[i:i+2],16) for i in (1,3,5)]
    return "#%02X%02X%02X"%tuple(round(x+(y-x)*t) for x,y in zip(a,b))
def n(v): return ("%.1f"%v).rstrip("0").rstrip(".")
def pol(p,extra): return '<polygon points="%s" %s></polygon>'%(" ".join(n(x)+","+n(y) for x,y in p),extra)

def persona(x,base,h,color,op=1):
    w=h*.36; c=h*.125
    return (f'<g fill="{color}" opacity="{op}"><circle cx="{n(x)}" cy="{n(base-h+c)}" r="{n(c)}"></circle>'
            f'<rect x="{n(x-w/2)}" y="{n(base-h*.71)}" width="{n(w)}" height="{n(h*.42)}" rx="{n(h*.12)}"></rect>'
            f'<rect x="{n(x-w*.38)}" y="{n(base-h*.42)}" width="{n(w*.34)}" height="{n(h*.42)}" rx="{n(h*.05)}"></rect>'
            f'<rect x="{n(x+w*.04)}" y="{n(base-h*.42)}" width="{n(w*.34)}" height="{n(h*.42)}" rx="{n(h*.05)}"></rect></g>')

def escena(W,H,luz=(1,1,1),gente=2,alarma=False,anim=False,uid="e"):
    """Pasillo en perspectiva. luz: tres lámparas, de la más cercana a la del fondo. Todo son polígonos y degradados lineales: GDI+ los dibuja igual."""
    vx,vy=W*.735,H*.56; hw,hh=W*.084,H*.16
    P=lambda X,Y,z:(vx+X*hw/z, vy+Y*hh/z)
    ON=dict(pared="#E8C75F",paredD="#D2B04A",techo="#B99B45",suelo="#A58735",fondo="#D9B954",hueco="#6B5720",raya="#C9A640")
    OFF=dict(pared="#3B3214",paredD="#2E270F",techo="#1C180B",suelo="#191509",fondo="#262010",hueco="#0D0B05",raya="#463C19")
    if alarma: OFF=dict(pared="#3A2410",paredD="#43230F",techo="#1D130A",suelo="#22130A",fondo="#5A2A10",hueco="#120A05",raya="#472C14")
    c=lambda k,l:mez(OFF[k],ON[k],l)
    l1,l2,l3=luz; med=lambda a,b,q=.5:a+(b-a)*q
    s=[f'<svg aria-hidden="true" width="{W}" height="{H}" viewBox="0 0 {W} {H}" style="position:absolute;left:0;top:0;display:block">','<defs>']
    # Cada lámpara ilumina su tramo: el color cambia entre lámparas (z .40-.50 y .62-.72), más allá de la zona del texto.
    def grad(i,k,f,vert=False):
        (a,b,cc)=[c(k,med(l,(l1+l2+l3)/3,.12)) for l in luz]; x1,x2=f(.40),f(.72); o=lambda z:n((f(z)-x1)/(x2-x1)*100)
        pos=f'x1="0" x2="0" y1="{n(x1)}" y2="{n(x2)}"' if vert else f'y1="0" y2="0" x1="{n(x1)}" x2="{n(x2)}"'
        s.append(f'<linearGradient id="{uid}{i}" gradientUnits="userSpaceOnUse" {pos}><stop offset="0%" stop-color="{a}"></stop><stop offset="{o(.50)}%" stop-color="{b}"></stop><stop offset="{o(.62)}%" stop-color="{b}"></stop><stop offset="100%" stop-color="{cc}"></stop></linearGradient>')
    grad("i","pared",lambda z:vx-hw/z); grad("d","paredD",lambda z:vx+hw/z); grad("t","techo",lambda z:vy-hh/z,True); grad("s","suelo",lambda z:vy+hh/z,True)
    s.append('</defs>')
    z0=.05
    s.append(pol([P(-1,-1,z0),P(-1,-1,1),P(-1,1,1),P(-1,1,z0)],f'fill="url(#{uid}i)"'))
    s.append(pol([P(1,-1,z0),P(1,-1,1),P(1,1,1),P(1,1,z0)],f'fill="url(#{uid}d)"'))
    s.append(pol([P(-1,-1,z0),P(1,-1,z0),P(1,-1,1),P(-1,-1,1)],f'fill="url(#{uid}t)"'))
    s.append(pol([P(-1,1,z0),P(1,1,z0),P(1,1,1),P(-1,1,1)],f'fill="url(#{uid}s)"'))
    s.append(pol([P(-1,-1,1),P(1,-1,1),P(1,1,1),P(-1,1,1)],f'fill="{c("fondo",med(l3,l2,.2))}"'))
    # papel pintado: rayas en perspectiva
    for k in range(1,15):
        z=1-k*.062
        if z<.1: break
        l=l1 if z<.42 else l2 if z<.68 else l3
        for lado in (-1,1):
            a,b=P(lado,-1,z),P(lado,.84,z)
            if -5<a[0]<W+5: s.append(f'<line x1="{n(a[0])}" y1="{n(a[1])}" x2="{n(b[0])}" y2="{n(b[1])}" stroke="{c("raya",l)}" stroke-width="{n(min(3,.55/z))}" opacity="{".22" if a[0]<W*.52 else ".55"}"></line>')
    # zócalo
    for lado in (-1,1): s.append(pol([P(lado,.86,z0),P(lado,.86,1),P(lado,1,1),P(lado,1,z0)],f'fill="{c("hueco",.35*l1)}" opacity=".45"'))
    s.append(pol([P(-1,.86,1),P(1,.86,1),P(1,1,1),P(-1,1,1)],f'fill="{c("hueco",.3)}" opacity=".45"'))
    # huecos de otras salas
    s.append(pol([P(1,-.45,.40),P(1,-.45,.55),P(1,1,.55),P(1,1,.40)],f'fill="{c("hueco",l2*.9)}"'))
    s.append(pol([P(-1,-.45,.70),P(-1,-.45,.86),P(-1,1,.86),P(-1,1,.70)],f'fill="{c("hueco",l3*.9)}"'))
    # retícula del techo
    for X in (-.5,.5): 
        a,b=P(X,-1,z0),P(X,-1,1); s.append(f'<line x1="{n(a[0])}" y1="{n(a[1])}" x2="{n(b[0])}" y2="{n(b[1])}" stroke="{c("hueco",(l1+l2)/2)}" stroke-width="1" opacity=".5"></line>')
    for z in (.24,.41,.66):
        a,b=P(-1,-1,z),P(1,-1,z); s.append(f'<line x1="{n(a[0])}" y1="{n(a[1])}" x2="{n(b[0])}" y2="{n(b[1])}" stroke="{c("hueco",(l1+l2)/2)}" stroke-width="1" opacity=".5"></line>')
    # lámparas: 0 apagada, 1 encendida, entre medias encendiéndose
    for i,(l,(a,b)) in enumerate(zip(luz,((.25,.37),(.44,.60),(.70,.92)))):
        q=[P(-.46,-1,a),P(.46,-1,a),P(.46,-1,b),P(-.46,-1,b)]
        cls=f' class="enc{i+1}"' if anim else ""
        if l>0 or anim:
            g=[P(-.72,-1,a*.94),P(.72,-1,a*.94),P(.72,-1,min(1,b*1.05)),P(-.72,-1,min(1,b*1.05))]
            f=[P(-.62,1,a),P(.62,1,a),P(.62,1,b),P(-.62,1,b)]
            s.append(f'<g{cls} opacity="{n(l)}">'+pol(g,'fill="#FFF3B0" opacity=".35"')+pol(f,'fill="#FFE99A" opacity=".38"')+'</g>')
        s.append(pol(q,f'fill="{mez("#4A4220","#FFFDF2",l)}" stroke="{mez("#0F0D06","#8E7630",l)}" stroke-width="1.5"'+cls.replace("enc","tub")))
        for X in (-.16,.16):
            u,v=P(X,-1,a),P(X,-1,b); s.append(f'<line x1="{n(u[0])}" y1="{n(u[1])}" x2="{n(v[0])}" y2="{n(v[1])}" stroke="{mez("#2B2611","#E9D78C",l)}" stroke-width="{n(1.6/b*.6)}"></line>')
    if alarma:
        a=P(-.3,-.86,1); s.append(f'<rect x="{n(a[0]-9)}" y="{n(a[1]-7)}" width="{n(hw*.6+18)}" height="19" rx="9" fill="#FF7A2B" opacity=".28"></rect><rect x="{n(a[0])}" y="{n(a[1])}" width="{n(hw*.6)}" height="5" rx="2" fill="#FF9A4D"></rect>')
    if gente:
        z=.60; h=1.24*hh/z; base=P(0,1,z)[1]; col="#C98B4E" if alarma else INK if l3>.5 else "#B49D52"
        xs=(-.27,.27) if gente==2 else (-.27,)
        for X in xs:
            x=P(X,1,z)[0]; s.append(f'<ellipse cx="{n(x)}" cy="{n(base)}" rx="{n(h*.24)}" ry="{n(h*.045)}" fill="#0D0B05" opacity=".35"></ellipse>')
        if gente==2: 
            x1,x2=P(-.27,1,z)[0],P(.27,1,z)[0]; s.append(f'<line x1="{n(x1)}" y1="{n(base-h*.52)}" x2="{n(x2)}" y2="{n(base-h*.52)}" stroke="{col}" stroke-width="{n(h*.085)}"></line>')
        for X in xs: s.append(persona(P(X,1,z)[0],base,h,col))
    s.append('</svg>'); return "".join(s)

def rasgado(W,y=0,color=PAPEL,seed=7,alto=12):
    r=random.Random(seed); pts=[]; x=0
    while x<W: pts.append((x,3+r.random()*(alto-5))); x+=r.choice((9,13,17,22,28))
    pts.append((W,5)); arr=[(a,max(0,b-2.6-r.random()*1.6)) for a,b in pts]
    return (f'<svg aria-hidden="true" width="{W}" height="{alto}" viewBox="0 0 {W} {alto}" style="position:absolute;left:0;top:{y}px;display:block">'
        +pol(arr+[(W,alto),(0,alto)],'fill="#FFF9DF"')+pol(pts+[(W,alto),(0,alto)],f'fill="{color}"')+'</svg>')

IC=dict(
 ok='<path d="M5 12.5l4.5 4.5L19 7.5"></path>', bajar='<path d="M12 4v11"></path><path d="M7 11l5 5 5-5"></path><path d="M5 20h14"></path>',
 jugar='<path d="M8 5l11 7-11 7z" fill="currentColor"></path>', carpeta='<path d="M3 6.5h6l2 2.5h10v10H3z"></path>', buscar='<circle cx="10.5" cy="10.5" r="6"></circle><path d="M15 15l5.5 5.5"></path>',
 repetir='<path d="M19.5 12a7.5 7.5 0 1 1-2.2-5.3"></path><path d="M19.8 3.5v4.2h-4.2"></path>', copiar='<path d="M8 8h11v12H8z"></path><path d="M16 8V4H5v12h3"></path>',
 encender='<path d="M12 3.5v8"></path><path d="M7 6.5a7.5 7.5 0 1 0 10 0"></path>', aviso='<path d="M12 4.5v9"></path><path d="M12 18.6v.4"></path>', cerrar='<path d="M6.5 6.5l11 11"></path><path d="M17.5 6.5l-11 11"></path>',
 quitar='<path d="M5 7h14"></path><path d="M9.5 7V4.5h5V7"></path><path d="M7 7l1 13h8l1-13"></path>', atras='<path d="M19 12H5.5"></path><path d="M11 6l-6 6 6 6"></path>', pausa='<path d="M9 6v12"></path><path d="M15 6v12"></path>',
 pregunta='<path d="M8.8 9.2a3.2 3.2 0 1 1 4.6 2.9c-1 .5-1.4 1-1.4 2"></path><path d="M12 17.2v.3"></path>', enlace='<circle cx="6" cy="12" r="2.6"></circle><circle cx="18" cy="12" r="2.6"></circle><path d="M8.6 12h6.8"></path>', punto='<rect x="9.5" y="9.5" width="5" height="5" fill="currentColor" stroke="none"></rect>')
def ico(k,t=20,g=2): return f'<svg aria-hidden="true" width="{t}" height="{t}" viewBox="0 0 24 24" fill="none" stroke="currentColor" stroke-width="{g}" stroke-linecap="square" stroke-linejoin="miter" style="flex:none;display:block">{IC[k]}</svg>'

def marca(t,uid=None):
    uid=uid or f"m{t}"
    """Logo A dibujado para cada tamaño (no reducido)."""
    if t<=16:
        px=lambda x,y,w,h,c="#211B08":f'<rect x="{x}" y="{y}" width="{w}" height="{h}" fill="{c}"></rect>'
        def gente(x,y): return px(x+1,y,2,1)+px(x,y+1,4,2)+px(x+1,y+3,2,1)+px(x,y+4,4,1)+px(x-1,y+5,6,4)+px(x,y+9,4,16-y-9)
        d=('<rect width="16" height="16" rx="2" fill="#EBCB62"></rect>'+px(2,0,12,3,"#6B5720")+px(4,0,8,2,"#FFFDF2")+gente(2,4)+gente(10,5)+px(7,10,2,2)); vb=16
    elif t<=32: d=('<rect width="32" height="32" rx="4" fill="#211B08"></rect><rect x="1" y="1" width="30" height="30" rx="3" fill="#E8C75F"></rect><polygon points="1,24 7,20 25,20 31,24 31,28 28,31 4,31 1,28" fill="#A58735"></polygon><polygon points="5,3 27,3 23,9 9,9" fill="#FFFDF2" stroke="#211B08" stroke-width="1.5"></polygon>'
        '<g fill="#211B08"><circle cx="11" cy="14" r="3"></circle><circle cx="21" cy="14" r="3"></circle><rect x="7" y="18" width="8" height="7" rx="2.5"></rect><rect x="17" y="18" width="8" height="7" rx="2.5"></rect><rect x="11" y="19.5" width="10" height="2.5"></rect><rect x="8" y="23" width="2.6" height="6"></rect><rect x="11.6" y="23" width="2.6" height="6"></rect><rect x="18" y="23" width="2.6" height="6"></rect><rect x="21.6" y="23" width="2.6" height="6"></rect></g>'); vb=32
    elif t<=48:
        d=('<rect width="48" height="48" rx="6" fill="#211B08"></rect><clipPath id="%s"><rect x="1.5" y="1.5" width="45" height="45" rx="4.500"></rect></clipPath><g clip-path="url(#%s)"><rect width="48" height="48" fill="#DDBD58"></rect><polygon points="0,0 12,11 12,34 0,44" fill="#EACB66"></polygon><polygon points="48,0 36,11 36,34 48,44" fill="#CBA843"></polygon><polygon points="0,0 48,0 36,11 12,11" fill="#B0923D"></polygon><polygon points="0,44 12,34 36,34 48,44 48,48 0,48" fill="#A58735"></polygon>'
           '<polygon points="8,1 40,1 32,10 16,10" fill="#FFFDF2" stroke="#211B08" stroke-width="1.6"></polygon><g fill="#211B08"><circle cx="15.5" cy="18.500" r="4"></circle><circle cx="32.5" cy="18.500" r="4"></circle><rect x="10" y="24" width="11" height="12" rx="3.500"></rect><rect x="27" y="24" width="11" height="12" rx="3.500"></rect><rect x="18" y="27" width="12" height="3"></rect><rect x="11" y="33" width="4" height="11" rx="1"></rect><rect x="16.500" y="33" width="4" height="11" rx="1"></rect><rect x="27.500" y="33" width="4" height="11" rx="1"></rect><rect x="33" y="33" width="4" height="11" rx="1"></rect></g></g>'%(uid,uid)); vb=48
    else:
        d=('<rect width="256" height="256" rx="30" fill="#211B08"></rect><clipPath id="%s"><rect x="7" y="7" width="242" height="242" rx="24"></rect></clipPath><g clip-path="url(#%s)"><rect width="256" height="256" fill="#D9B954"></rect>'
        '<polygon points="0,0 72,62 72,170 0,240" fill="#EACB66"></polygon><polygon points="256,0 184,62 184,170 256,240" fill="#CBA843"></polygon><polygon points="0,0 256,0 184,62 72,62" fill="#B0923D"></polygon><polygon points="0,240 72,170 184,170 256,240 256,256 0,256" fill="#A58735"></polygon>'
        '<polygon points="40,7 216,7 168,54 88,54" fill="#FFFDF2" stroke="#211B08" stroke-width="6"></polygon><line x1="104" y1="8" x2="116" y2="53" stroke="#E2CE7C" stroke-width="5"></line><line x1="152" y1="8" x2="140" y2="53" stroke="#E2CE7C" stroke-width="5"></line><polygon points="66,186 190,186 236,256 20,256" fill="#FFE99A" opacity=".45"></polygon>'%(uid,uid)
        +'<rect x="88" y="146" width="80" height="15" fill="#211B08"></rect>'+persona(88,234,146,"#211B08")+persona(168,234,146,"#211B08")+'</g>'); vb=256
    return f'<svg role="img" aria-label="Logo de Escape LAN" width="{t}" height="{t}" viewBox="0 0 {vb} {vb}" style="flex:none;display:block">{d}</svg>'

FUENTES='<link rel="stylesheet" href="https://fonts.googleapis.com/css2?family=Barlow+Condensed:wght@500;600;700&amp;display=swap">'
def pagina(nombre,titulo,cuerpo,w,h,css="",fuentes=FUENTES):
    t=f'''<!doctype html>
<html lang="es">
<head>
<meta charset="utf-8">
<title>{titulo}</title>
<script src="./support.js"></script>
</head>
<body>
<x-dc>
<helmet>
{fuentes}
<style>
body{{margin:0}}
a{{color:{INK}}}a:hover{{color:#000}}
input::placeholder{{color:#6B5A1E;opacity:1}}
{css}
</style>
</helmet>
{cuerpo}
</x-dc>
<script type="text/x-dc" data-dc-script data-props='{{"$preview":{{"width":{w},"height":{h}}}}}'>
class Component extends DCLogic {{
renderVals() {{ return {{}}; }}
}}
</script>
</body>
</html>
'''
    (PROY/nombre).write_text(t,encoding="utf-8",newline="\n"); return nombre

# Dibuja los cuatro tamaños del logo (son dibujos distintos) con Edge sin ventana y arma recursos\logo.ico
import subprocess,sys,pathlib,struct,io
sys.path.insert(0,str(pathlib.Path(__file__).parent)); from base import marca
from PIL import Image
D=pathlib.Path(__file__).parent/"icono"; E=r"C:\Program Files (x86)\Microsoft\Edge\Application\msedge.exe"; ims=[]; D.mkdir(exist_ok=True)
for t in (256,48,32,16):
    h=D/f"{t}.html"; p=D/f"{t}.png"; p.unlink(missing_ok=True)
    h.write_text(f'<!doctype html><style>html,body{{margin:0;background:transparent}}svg{{position:absolute;left:0;top:0}}</style>{marca(t)}',encoding="utf-8")
    subprocess.run([E,"--headless=new","--disable-gpu","--hide-scrollbars","--force-device-scale-factor=1","--default-background-color=00000000",f"--user-data-dir={D/('perfil%d'%t)}","--window-size=600,600",f"--screenshot={p}",h.as_uri()],check=True,capture_output=True,timeout=50)
    ims.append(Image.open(p).convert("RGBA").crop((0,0,t,t)))
b=[]
for im in ims: s=io.BytesIO(); im.save(s,"PNG",optimize=True); b.append(s.getvalue())
o=6+16*len(ims); cab=struct.pack("<HHH",0,1,len(ims)); cu=b""
for im,x in zip(ims,b): w=im.width%256; cab+=struct.pack("<BBBBHHII",w,w,0,0,1,32,len(x),o+len(cu)); cu+=x
pathlib.Path(sys.argv[1]).write_bytes(cab+cu); print([ (i.size,i.getpixel((0,0)),i.getpixel((i.width//2,i.width//2))) for i in ims])

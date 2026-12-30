"""Composição da montagem, sem texto e áudio. Windows, OpenGL 4.3."""
import json, struct, subprocess as sp, time
from pathlib import Path
import imageio_ffmpeg as ff
from Astrolabio import render as gl
from ctypes import byref, create_string_buffer, c_void_p, c_char_p, c_float
from math import sin, pi

HERE = Path(__file__).resolve().parent
ROOT = HERE.parents[1]
ART = ROOT/'Art/Filme'
FF = ff.get_ffmpeg_exe()
W,H,FPS = 1920,1080,24
TRIANGLE = """
out vec2 tela;
void main(){
    vec2 p=vec2((gl_VertexID<<1)&2,gl_VertexID&2);
    tela=p;
    gl_Position=vec4(p*2.-1.,0.,1.);
}
"""
def cortes():
    data = []
    for linha in (ART/'roteiro/cortes.txt').read_text(encoding='utf8').splitlines():
        if not linha.strip() or linha.startswith('#'): continue
        ts, plano, *fade = linha.split()
        data.append((round(float(ts)*FPS),plano,int(fade[0]) if fade else 0))
    assert data[0][0]==0 and data[-1]==(570*FPS,'fim',0)
    assert all(a[0]+a[2]<b[0] for a,b in zip(data,data[1:]))
    return data

def variantes():
    js = json.loads((ART/'roteiro/kaya.json').read_text(encoding='utf8'))
    return {p:(i+1,j+1) for i,row in enumerate(js) for j,p in enumerate(row)}

def origem(heroi,plano,alt):
    individual = ART/f'quadros/{heroi}/{plano:04}.png'
    if individual.is_file():return individual,0,0
    prancha,cel=divmod(plano,100)
    if heroi=='kaya' and plano in alt:
        k,c=alt[plano]
        return ART/f'quadros/kaya/{k:02}.png',0,c
    return ART/f'quadros/{prancha:02}.png',prancha,cel

def textura():
    tex=gl.one(gl.GenTextures)
    gl.BindTexture(3553,tex)
    for k in (10242,10243): gl.TexParameteri(3553,k,33071)
    for k in (10240,10241): gl.TexParameteri(3553,k,9729)
    return tex

def enviar(tex,w,h,rgb):
    assert len(rgb)==w*h*3,(w,h,len(rgb))
    gl.BindTexture(3553,tex)
    gl.TexImage2D(3553,0,32849,w,h,0,6407,5121,c_char_p(rgb))

def carregar(p):
    with p.open('rb') as f:
        w,h=struct.unpack('>II',f.read(24)[16:24])
    rgb=sp.check_output([FF,'-v','error','-i',str(p),'-frames:v','1','-pix_fmt','rgb24','-f','rawvideo','-'])
    tex=textura()
    enviar(tex,w,h,rgb)
    return tex,w,h

def enquadrar(sheet,cell,w,h,plano,ini,fim,k):
    if cell:
        row,col=divmod(cell-1,3)
        n=3
        if sheet==6 and cell>=7: row,col,n=2,cell-7,4
        x,y,l,a=col*w/n,row*h/3,w/n,h/3
    else:x,y,l,a=0,0,w,h
    # Descartar apenas a emenda de impressão e preservar a proporção de cada plano.
    cy={607:.48,608:.39,609:.46,610:.43}.get(plano,.50)
    rw=min(l-11,(a-10)*W/H)
    rh=rw*H/W
    left=x+(l-rw)*.5
    top=y+(a-rh)*cy
    # Uma lente sobre o desenho inteiro, com um ponto de interesse constante.
    d=(fim-ini)/FPS
    f=min(1.,(k-ini)/(fim-ini))
    t=.65*f+.35*f*f*(3-2*f)
    sentido=(ini//6+plano)%5
    if sentido in (1,3):t=1.-t
    z=min(.097,.017*d)
    if plano in (106,308,501,704,901,1201,1306,1509):z*=1.24
    if sentido==4 and d>3:
        cut=z
        c=(.20+.60*t,.37)
    else:
        cut=z*t
        c={103:(.63,.32),104:(.64,.36),105:(.47,.44),107:(.48,.30),109:(.72,.53),
           306:(.63,.40),402:(.38,.28),407:(.6,.34),602:(.35,.43),603:(.52,.36),
           605:(.64,.43),801:(.34,.33),809:(.45,.6),901:(.66,.26),906:(.56,.58),
           908:(.29,.39),1007:(.48,.36),1107:(.34,.44),1108:(.58,.36),
           1204:(.45,.4),1206:(.68,.34),1306:(.68,.54),1509:(.53,.52)}.get(plano,(.48,.42))
    return ((left+rw*cut*c[0])/w,(top+rh*cut*c[1])/h,rw*(1.-cut)/w,rh*(1.-cut)/h)

def filmar(heroi,destino):
    alt=variantes()
    data=cortes()
    for _,p,_ in data[:-1]:
        if p.isdigit():
            path,_,_=origem(heroi,int(p),alt)
            if not path.is_file():raise FileNotFoundError(path)
    gl.gl('Uniform4f','iffff')
    gl.gl('PixelStorei','ui')
    gl.PixelStorei(3317,1)
    gl.PixelStorei(3333,1)
    prog=gl.program(TRIANGLE,(HERE/'luz.glsl').read_text(encoding='utf8')+'\n'+(HERE/'projecao.frag').read_text(encoding='utf8'))
    target,_=gl.target(W,H)
    gl.Viewport(0,0,W,H)
    gl.BindFramebuffer(36160,target)
    gl.UseProgram(prog)
    u={name:gl.GetUniformLocation(prog,name.encode()) for name in 'atual anterior lugar antes inst dissolve entrada saida plano previo'.split()}
    gl.Uniform1i(u['atual'],0)
    gl.Uniform1i(u['anterior'],1)
    gl.ActiveTexture(33984)
    anim=textura()
    raw=create_string_buffer(W*H*3)
    sheets={}
    clock=time.perf_counter()
    # O corte limpo fica em cache. Trocar uma fala não exige projetar os desenhos outra vez.
    enc=[FF,'-y','-loglevel','error','-f','rawvideo','-s',f'{W}x{H}','-pix_fmt','rgb24','-r','24','-i','-',
         '-vf','scale=out_color_matrix=bt709:out_range=tv,format=yuv420p','-colorspace','bt709','-color_primaries','bt709','-color_trc','bt709',
         '-c:v','h264_nvenc','-preset','p4','-rc','constqp','-qp','14','-g','48','-an',str(destino)]
    p=sp.Popen(enc,stdin=sp.PIPE)
    prev=anim,0,(0,0,1,1)
    try:
        for (ini,src,fade),(fim,_,_) in zip(data,data[1:]):
            gl.ActiveTexture(33984)
            movie=None
            if src.isdigit():
                plano=int(src)
                path,sheet,cell=origem(heroi,plano,alt)
                if path not in sheets:sheets[path]=carregar(path)
                tex,w,h=sheets[path]
            else:
                plano=0
                tex=anim
                nome,tc=src.split('@')
                movie=sp.Popen([FF,'-v','error','-ss',tc,'-i',str(ART/f'planos/{nome}.mp4'),'-frames:v',str(fim-ini),
                                '-pix_fmt','rgb24','-f','rawvideo','-'],stdout=sp.PIPE)
            gl.ActiveTexture(33985)
            gl.BindTexture(3553,prev[0])
            gl.Uniform1i(u['previo'],prev[1])
            gl.Uniform4f(u['antes'],*prev[2])
            gl.ActiveTexture(33984)
            gl.BindTexture(3553,tex)
            gl.Uniform1i(u['plano'],plano)
            for k in range(ini,fim):
                if movie:
                    enviar(tex,W,H,movie.stdout.read(W*H*3))
                    frame=(0,0,1,1)
                else:frame=enquadrar(sheet,cell,w,h,plano,ini,fim,k)
                gl.Uniform4f(u['lugar'],*frame)
                gl.Uniform1f(u['inst'],k/FPS)
                gl.Uniform1f(u['dissolve'],min(1.,(k-ini+1)/max(1,fade)))
                gl.Uniform1f(u['entrada'],min(1.,(k+1)/19))
                gl.Uniform1f(u['saida'],min(1.,(570*FPS-k)/29))
                gl.DrawArrays(4,0,3)
                gl.ReadPixels(0,0,W,H,6407,5121,raw)
                p.stdin.write(raw)
            if movie:
                movie.stdout.close()
                assert movie.wait()==0
            prev=tex,plano,frame
            err=gl.GetError()
            if err:raise RuntimeError(err)
            print(f'{fim/FPS:06.2f}s de 570 | plano {src} | {fim/(time.perf_counter()-clock):.0f} qps',flush=True)
    finally:
        p.stdin.close()
        assert p.wait()==0

if __name__=='__main__':
    import sys
    h=sys.argv[1] if len(sys.argv)>1 else 'anahi'
    dest=ROOT/f'Builds/Filme/{h}/limpo.mp4'
    dest.parent.mkdir(exist_ok=True,parents=True)
    filmar(h,dest)

"""Plano de 12 s da Lua de Sangue. Execute com Python no Windows.

Usa o contexto OpenGL do Astrolábio, numpy, imageio_ffmpeg e, para
os três quadros de prova de --test, Pillow. Não requer texturas externas.
"""
from pathlib import Path
import argparse
import subprocess
import sys
import tempfile
import time

import numpy as np

here = Path(__file__).resolve().parent
sys.dont_write_bytecode = True
sys.path.insert(0, str(here.parent / 'Astrolabio'))
import render as gl

vertex = """
void main() {
    gl_Position = vec4((gl_VertexID==1) ? 3.0 : -1.0,
                       (gl_VertexID==2) ? 3.0 : -1.0, 0.0, 1.0);
}
"""

def frames(w, h, moments):
    program = gl.program(vertex, (here / 'oceano.frag').read_text(encoding='utf8'))
    gl.target(w, h)
    gl.Disable(2929)
    gl.Viewport(0, 0, w, h)
    gl.UseProgram(program)
    gl.Uniform1f(gl.GetUniformLocation(program, b'height'), h)
    instant = gl.GetUniformLocation(program, b't')
    rgb = np.empty((h, w, 3), dtype=np.uint8)
    for second in moments:
        gl.Uniform1f(instant, second)
        gl.DrawArrays(4, 0, 3)
        gl.ReadPixels(0, 0, w, h, 6407, 5121, rgb.ctypes.data)
        error = gl.GetError()
        if error:
            raise RuntimeError(error)
        yield rgb[::-1]

def test():
    from PIL import Image
    moments = [1., 5.5, 9.]
    for second, frame in zip(moments, frames(1280, 720, moments)):
        path = Path(tempfile.gettempdir()) / f'Exzel_Lua_{second}.jpg'
        Image.fromarray(frame).save(path, quality=96)
        print(path)

def film():
    import imageio_ffmpeg
    dst = here.parents[2] / 'Art/Filme/planos/lua.mp4'
    dst.parent.mkdir(parents=True, exist_ok=True)
    rate, seconds, w, h = 24, 12, 2560, 1440
    cmd = [imageio_ffmpeg.get_ffmpeg_exe(), '-y', '-v', 'error',
           '-f', 'rawvideo', '-pix_fmt', 'rgb24', '-s', f'{w}x{h}',
           '-r', str(rate), '-i', '-', '-an',
           '-vf', 'scale=1920:1080:flags=lanczos:in_range=full:out_range=tv:out_color_matrix=bt709,format=yuv420p',
           '-colorspace', 'bt709', '-color_primaries', 'bt709', '-color_trc', 'bt709',
           '-c:v', 'libx264', '-crf', '14', '-threads', '4', '-preset', 'veryfast',
           '-movflags', '+faststart', str(dst)]
    start = time.perf_counter()
    with subprocess.Popen(cmd, stdin=subprocess.PIPE, creationflags=subprocess.CREATE_NO_WINDOW) as proc:
        for i, frame in enumerate(frames(w, h, (i/rate for i in range(rate*seconds)))):
            proc.stdin.write(np.ascontiguousarray(frame))
            if i % rate == 0:
                print(f'{i//rate} s, {time.perf_counter()-start:.1f} s de render', flush=True)
        proc.stdin.close()
        if proc.wait():
            raise RuntimeError('Erro ao gravar vídeo')
    print(dst)

if __name__ == '__main__':
    parser = argparse.ArgumentParser(description=__doc__)
    parser.add_argument('--test', action='store_true')
    args = parser.parse_args()
    test() if args.test else film()

from PIL import Image
N=('gola','gola-costas','cintura','cintura-c','cintura-f','punho','manga','calcao','calcao-f','calcao-c','calcao-lado','cos')
o=Image.new('RGB',(4*480,3*480))
for i,n in enumerate(N): o.paste(Image.open('Builds/kaya/fotos/_bo-%s.png'%n).convert('RGB').resize((480,480)),(i%4*480,i//4*480))
o.save('Builds/kaya/fotos/_bo.jpg')

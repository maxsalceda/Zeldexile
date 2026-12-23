import sys
from PIL import Image
out,cols,size=sys.argv[1],int(sys.argv[2]),int(sys.argv[3]); fs=sys.argv[4:]
r=-(-len(fs)//cols); W=Image.new("RGB",(cols*size,r*size),(90,95,100))
for i,f in enumerate(fs):
    im=Image.open(f).convert("RGB"); im.thumbnail((size,size)); W.paste(im,(i%cols*size+(size-im.width)//2,i//cols*size))
W.save(out)

from PIL import Image
o=Image.new('RGB',(1920,1280))
for i,n in enumerate(('c1','c2','c3','m1','m2','m3')): o.paste(Image.open('Builds/kaya/fotos/_db-%s.png'%n).convert('RGB'),(i%3*640,i//3*640))
o.save('Builds/kaya/fotos/_db.jpg',quality=90)

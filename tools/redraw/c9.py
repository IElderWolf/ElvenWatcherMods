from c5 import *
from PIL import ImageDraw,ImageFont
o=np.asarray(Image.open(ORI+'LinaStand.png').convert('RGBA'));print(o.shape)
m=o[...,3]==255;ko=key(o);M={}
for d in NEW:
    n=im(read(path(d))['LinaStand']);mm=collections.defaultdict(collections.Counter)
    u,c=np.unique(np.stack([ko[m],key(n)[m]],1),axis=0,return_counts=True)
    for (a,b),q in zip(u.tolist(),c.tolist()):mm[a][b]+=q
    M[d]=mm
pickle.dump(M,open('stand.pkl','wb'))
tot=sorted(M[NEW[0]],key=lambda k:-sum(M[NEW[0]][k].values()))
ch=[k for k in tot if M[NEW[0]][k].most_common(1)[0][0]!=k and sum(M[NEW[0]][k].values())>60]
print(len(tot),len(ch))
for k in ch[:60]:print('%06x'%k,sum(M[NEW[0]][k].values()),['%06x'%M[d][k].most_common(1)[0][0] for d in NEW],[round(M[d][k].most_common(1)[0][1]/sum(M[d][k].values()),2) for d in NEW[:1]])
s=min(1,620/o.shape[0]);W=int(o.shape[1]*s);I=Image.new('RGB',((W+10)*5,(630+110)*2),(70,76,90));dr=ImageDraw.Draw(I);ft=ImageFont.truetype('/usr/share/fonts/truetype/dejavu/DejaVuSans-Bold.ttf',16)
for i,d in enumerate(NEW):
    R=read(path(d));a=Image.open(io.BytesIO(R['LinaStand'])).convert('RGBA').resize((W,int(o.shape[0]*s)));x=i%5*(W+10);y=i//5*740
    I.paste(a,(x,y),a);p=Image.open(io.BytesIO(R['#preview'])).convert('RGBA').crop((0,0,144,64)).resize((288,128),0);I.paste(p,(x,y+610),p);dr.text((x+5,y+2),d,font=ft,fill='white')
I.save('ns.png');print(I.size)

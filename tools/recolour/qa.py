from build2 import *
import random
bad=0
for n in NEWS:
    for rel in RELS:
        a,b=PK[rel][n],rd('out/'+rel%n)
        assert list(a)==list(b),(n,rel)
        for k in a:
            if k=='#attacks':continue
            if SKIP(k):assert a[k]==b[k];continue
    k='LINA';x,y=dec(a[k]),dec(b[k]);assert (x[...,3]==y[...,3]).all()
    x,y=dec(rd(D+RELS[0]%n)['H001']),dec(rd('out/'+RELS[0]%n)['H001']);print(n,'alpha same',(x[...,3]==y[...,3]).all(),'changed %.0f%%'%(100*(x!=y).any(-1).mean()))
L=['Боевая','Грозовой опал','Лунный фарфор','Медный рассвет','Тень','Звёздная бездна']
W=Image.new('RGBA',(6*300,1180),(84,92,104,255))
for i,n in enumerate(L):
    m=rd('out/'+RELS[1]%n);o=rd('out/'+RELS[0]%n)
    v=Image.fromarray(dec(m['勝利結算1']));
    if i==0:print('v',v.size)
    def put_(im,y,h):
        bb=im.getbbox();im=im.crop(bb);im.thumbnail((294,h));W.alpha_composite(im,(i*300+3,y))
    put_(v.crop((0,0,v.width//4 if v.width>3000 else v.width,v.height//2 if v.height>2500 else v.height)),0,330)
    put_(Image.fromarray(dec(o['LinaStand'])),340,300)
    a=dec(open('out/HeroineOutfits/outfits/%s/戰士放傷害技能1.png'%n,'rb').read());put_(Image.fromarray(a[:a.shape[0]//5 if a.shape[0]>2000 else None,:600]),650,250)
    l=Image.fromarray(dec(m['LINA'])).crop((0,0,192,128)).resize((288,192),0);W.alpha_composite(l,(i*300+3,900))
W.convert('RGB').save('qa.png')

from mix import *
def rule(d,s,g,l,k=None):RULE.update(D=('Паладин',curve(SRC['white'],d)),K=('Паладин',curve(SRC['white'],k or d)),S=('Багровая',curve(SRC['crimson'],s)),G=('Вампир',curve(SRC['silver'],g)),L=('Боевая',curve(SRC['lining'],l)))
gun='c8d2dc 7f8c9a 55616e 333c46 191e24'
V={'A':(gun,'8a6a52 5a4232 3f2d23 281c17 150f0d','8f7560 54402f 382a21 241b16 130e0c','f0a050 c86a24 94481a 5e2c12 30160a'),
'B':(gun,'9aa06a 666c3c 484d2a 2e321d 181a10','8f7560 54402f 382a21 241b16 130e0c','d8b070 a07a44 745630 48361f 261c11'),
'C':(gun,'8a6a52 5a4232 3f2d23 281c17 150f0d','d8e0e8 8f9caa 626e7c 3c4550 1e242a','f0a050 c86a24 94481a 5e2c12 30160a','8a6a52 5a4232 3f2d23 281c17 150f0d'),
'D':(gun,'e08a4a b2602a 82421e 522814 2a150b','6a7480 404852 2c323a 1c2026 0e1013','6a7480 404852 343b44 232930 121518')}
if __name__=='__main__':
    P={n:rd(D+'HeroineOutfits/outfits/'+n+'.outfit') for n in NEED}
    W=Image.new('RGBA',(1500,1330),(84,92,104,255))
    S=[]
    for k,box in(('射手血量100%',(0,0,360,360)),('戰士血量100%',(0,0,320,360)),('法師血量100%',(0,0,320,360)),('LINA',(0,0,128,64))):
        A={n:dec(P[n][k]) for n in NEED};S.append((A,box))
    for j,(v,r) in enumerate(V.items()):
        rule(*r);x=0
        for A,box in S:
            a=A['Боевая'].copy();a[...,:3]=mix({n:q[...,:3] for n,q in A.items()});im=Image.fromarray(a).crop(box)
            im=im.resize((512,256),0) if box[2]==128 else im.resize((box[2]*9//10,box[3]*9//10));W.alpha_composite(im,(x if box[2]!=128 else 980,j*330));x+=330
    W.convert('RGB').save('v2.png')

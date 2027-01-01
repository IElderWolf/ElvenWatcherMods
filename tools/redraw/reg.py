from rn import *
def regions():
    R={};pg=-1;n=None
    for l in open(D+'Cover.atlas').read().replace('\r','').split('\n'):
        if l.endswith('.png'):pg+=1;n=None;continue
        if l and ':' not in l and not l.isdigit() and l.split()[0] and not l.replace(' ','').isdigit():n=l;R[n]=[pg,0,0,0,0,0]
        elif n and l.startswith('bounds'):R[n][1:5]=map(int,l[7:].split(','))
        elif n and l.startswith('rotate'):R[n][5]=int(l[7:])
    for k,(p,x,y,w,h,r) in R.items():
        if r in(90,270):w,h=h,w
        R[k]=(p,x//2,y//2,(w+1)//2,(h+1)//2)
    return R
RG=regions()
WHO=[n for n in RG if n.startswith(('Cloth','Ear','Eye','Face','Hair','L_','R_','Body','Bow','Skirt'))]
if __name__=='__main__':
    from PIL import ImageDraw
    O=orig();W=Image.new('RGB',(2000,1500),(90,110,140));d=ImageDraw.Draw(W);x=y=0;rh=0
    for n in WHO:
        p,a,b,w,h=RG[n];im=Image.fromarray(O[p][b:b+h,a:a+w].astype('uint8'));k=min(1,240/max(w,h));im=im.resize((max(1,int(w*k)),max(1,int(h*k))))
        if x+im.width>1980:x=0;y+=rh+16;rh=0
        W.paste(im,(x,y+12),im);d.text((x,y),n,fill=(255,255,255));x+=max(im.width,70)+8;rh=max(rh,im.height)
    W.crop((0,0,2000,y+rh+20)).save('/tmp/cov/reg.png')

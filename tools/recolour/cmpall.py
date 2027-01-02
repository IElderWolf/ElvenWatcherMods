from mix import *
import glob,sys
def names():return [os.path.basename(f)[:-7] for f in sorted(glob.glob(D+'HeroineOutfits/outfits/*.outfit'))]
def path(n):
    q='out/HeroineOutfits/outfits/%s.outfit'%n;return q if os.path.exists(q) else D+'HeroineOutfits/outfits/%s.outfit'%n
def lab(c):
    c=c/255.;c=np.where(c>.04045,((c+.055)/1.055)**2.4,c/12.92);x=c@np.array([[.4124,.2126,.0193],[.3576,.7152,.1192],[.1805,.0722,.9505]])/np.array([.9505,1,1.089]);f=np.where(x>.008856,np.cbrt(x),7.787*x+16/116);return np.stack([116*f[...,1]-16,500*(f[...,0]-f[...,1]),200*(f[...,1]-f[...,2])],-1)
if __name__=='__main__':
    K=['射手血量100%','戰士血量100%','法師血量100%'];N=names();P={n:{k:dec(rd(path(n))[k]) for k in K} for n in N}
    O={n:{k:dec(rd(D+'HeroineOutfits/outfits/%s.outfit'%n)[k]) for k in K} for n in NEED}
    R={k:regions({n:O[n][k][...,:3] for n in NEED}) for k in K}
    V={n:{r:np.median(np.concatenate([lab(P[n][k][R[k][r]][:,:3].astype(float)) for k in K]),0) for r in 'DKSGL'} for n in N}
    wt=dict(D=.25,K=.15,S=.25,G=.25,L=.1);pairs=[]
    for i,a in enumerate(N):
        for b in N[i+1:]:pairs.append((sum(wt[r]*np.linalg.norm(V[a][r]-V[b][r]) for r in wt),max(np.linalg.norm(V[a][r]-V[b][r]) for r in wt),a,b))
    for p in sorted(pairs)[:22]:print('%.1f  max %.1f  %s / %s'%p)
    from PIL import ImageDraw,ImageFont;F=ImageFont.truetype(glob.glob('/usr/share/fonts/**/DejaVuSans.ttf',recursive=True)[0],14)
    W=Image.new('RGBA',(8*240,3*300),(84,92,104,255));d=ImageDraw.Draw(W)
    for i,n in enumerate(N):
        x,y=i%8*240,i//8*300;im=Image.fromarray(P[n][K[1]]).crop((0,0,320,360)).resize((240,270));W.alpha_composite(im,(x,y+26));d.text((x+6,y+4),n,fill='white',font=F)
    W.convert('RGB').save(sys.argv[1] if len(sys.argv)>1 else 'all.png')

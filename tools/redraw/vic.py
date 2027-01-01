import sys,os,pickle,collections
sys.argv=['x','none'];cwd=os.getcwd()
exec(open('/root/w/bat/rec.py').read().replace('h>=max(1,.18*len(rk))','h>=max(1,.12*len(rk))').split("if __name__=='__main__'")[0])
os.chdir('/tmp/cov');sys.path.insert(0,'/tmp/cov')
from c5 import NEW,OLD,ALL,ORI,OD,read,im,path,key
FW,FH=350,450
A=lambda P:[[(x,y) for x,y in P]]
def PM(P):
    m=Image.new('L',(FW,FH),0);ImageDraw.Draw(m).polygon(P,fill=1);return np.asarray(m).astype(bool)
BUST=PM([(96,182),(104,160),(122,150),(150,146),(164,152),(180,140),(215,138),(230,158),(226,190),(206,206),(166,200),(148,210),(108,206)])
WAIST=PM([(118,196),(166,196),(208,200),(222,208),(224,226),(206,233),(168,243),(146,238),(118,232)])
SKIRT=PM([(104,229),(146,233),(166,243),(206,232),(224,226),(254,236),(252,275),(216,288),(160,278),(118,245)])
SASH=PM([(112,205),(122,196),(166,196),(203,200),(206,233),(168,243),(146,236),(112,231)])
TAS=PM([(136,158),(158,146),(176,146),(170,188),(136,188)]);UND=PM([(128,226),(190,226),(190,296),(128,296)])|PM([(136,112),(188,112),(188,136),(136,136)])
LN=[H('3c4027'),H('394324')]
def frs(a):return [(y,x) for y in range(0,a.shape[0],FH) for x in range(0,a.shape[1],FW) if (a[y:y+FH,x:x+FW,3]==255).any()]
def vote(mask,lab,lbl4):
    out=np.zeros(mask.shape,int)
    for j,sl in enumerate(nd.find_objects(lbl4),1):
        if sl is None:continue
        q=lbl4[sl]==j;out[sl][q]=np.bincount(lab[sl][q]).argmax()
    return out
def pieces(m,lab):
    # in some frames the bodice touches the sash by a few pixels: cut such a piece at its neck
    lb,c=nd.label(m);n=c
    for j,sl in enumerate(nd.find_objects(lb),1):
        q=lb[sl]==j;b=np.bincount(lab[sl][q],minlength=4)
        if (b>120).sum()<2:continue
        for it in range(1,6):
            e=nd.binary_erosion(q,iterations=it);l2,c2=nd.label(e);z=[i for i in range(1,c2+1) if (l2==i).sum()>70]
            vs={int(np.bincount(lab[sl][l2==i],minlength=4).argmax()) for i in z}
            if len(vs)>1:
                keep=np.isin(l2,z);ix=nd.distance_transform_edt(~keep,return_distances=False,return_indices=True);r=l2[ix[0],ix[1]]
                lb[sl][q]=n+r[q];n+=c2;break
    return lb
SH_=[]
def segv(a,k):
    S=np.zeros(k.shape,np.uint8);ref=None
    for y,x in frs(a):
        f=k[y:y+FH,x:x+FW]
        # how far the figure has moved: the dark line of the hem against the first frame
        q=np.isin(f,list(GREEN))
        if ref is None:ref=q;dy=dx=0
        else:
            best=None
            for ay in range(-14,15):
                for ax in range(-6,7):
                    s=(ref[100:300,60:290]&np.roll(q,(-ay,-ax),(0,1))[100:300,60:290]).sum()
                    if best is None or s>best[0]:best=(s,ay,ax)
            _,dy,dx=best
        mv=lambda m:np.roll(m,(dy,dx),(0,1))
        g=np.isin(f,list(GREEN));ln=np.isin(f,LN);wh=np.isin(f,list(WHITE));s=np.zeros(f.shape,int)
        lab=np.where(mv(BUST),1,np.where(mv(WAIST)|mv(SKIRT),2,3));lab2=lab;s+=vote(g&~ln,lab,pieces(g&~ln,lab))
        lab=np.where(mv(SASH)|mv(SKIRT),2,np.where(mv(BUST),1,3));s+=vote(ln,lab,nd.label(ln)[0])
        lb,c=nd.label(ln,np.ones((3,3)))
        for j,sl in enumerate(nd.find_objects(lb),1):
            if nd.center_of_mass(lb[sl]==j)[0]+sl[0].start<160+dy:s[sl][lb[sl]==j]=3
        lb=pieces(g,lab2);
        for j,sl in enumerate(nd.find_objects(lb),1):
            if sl is None:continue
            if nd.center_of_mass(lb[sl]==j)[0]+sl[0].start<152+dy:s[sl][lb[sl]==j]=3
        keep=vote(wh,(mv(TAS)|mv(UND)).astype(int),nd.label(wh,np.ones((3,3)))[0])
        s[wh&(keep==0)]=5
        # shading shared with skin and tights
        t=f==H('7d6264');lb,c=nd.label(wh)
        for j,sl in enumerate(nd.find_objects(lb),1):
            q=lb[sl]==j
            if not (q&~t[sl]).any():
                s2=tuple(slice(max(0,z.start-2),z.stop+2) for z in sl);r=nd.binary_dilation(lb[s2]==j,np.ones((3,3)),iterations=2)
                if not (r&wh[s2]&~t[s2]).any():s[sl][q]=0
        S[y:y+FH,x:x+FW]=s;SH_.append((dy,dx))
    S[a[...,3]<255]=0;return S
def newramps(d):
    o=key(np.asarray(Image.open(ORI+'射手血量100%.png').convert('RGBA')));q=key(im(read(path(d))['射手血量100%']))
    M=lambda c:[ '%06x'%v for v,_ in collections.Counter(q[o==H(c)].tolist()).most_common(6) if v!=H(c)]
    dr={'d1d783':M('d1d783')[0],'869a52':M('869a52')[0],'787d44':M('787d44')[0],'615e35':M('615e35')[0]};L=M('3c4027');dr['c3c86d']=mixc(dr['d1d783'],dr['869a52'],.3)
    deep=mixc(dr['615e35'],'000000',.28);dr.update({'3c4027':L[1],'394324':L[1]})
    cp=dict(dr);cp.update({'3c4027':L[0],'394324':L[0]})
    g={'e2dfdf':M('e2dfdf')[0],'a48891':M('a48891')[0],'7d6264':M('7d6264')[0]};g['c6b7bb']=mixc(g['e2dfdf'],g['a48891'],.4);g['f3f2f2']=g['e2dfdf'];g['dccfd2']=g['c6b7bb']
    return {1:dr,2:dr,3:cp,5:g,'trim':{}},L[1]
def paintv(a,k,S,d):
    if d in NEW:D,dk=newramps(d)
    else:
        sp=SPEC[d];D=ramps(sp);dk=R[sp[2]][4] if sp[2]=='black' else R[sp[2]][3]
    o=a.copy()
    for s in(1,2,3,5):
        for f,t in D[s].items():o[(S==s)&(k==H(f)),:3]=C(t)
    ln=(S==3)&np.isin(k,LN);thin=ln&~nd.binary_dilation(nd.binary_opening(ln,np.ones((3,3))),np.ones((3,3)),iterations=2);o[thin,:3]=C(dk)
    op=a[...,3]==255
    for f,t in D['trim'].items():o[(k==H(f))&op,:3]=C(t)
    return o
if __name__=='__main__':
    cv=np.array([[110,110,110],[60,90,255],[255,60,60],[60,220,80],[0,0,0],[255,220,60]],np.uint8)
    G={}
    for n in(1,2,3):
        a=np.array(Image.open(ORI+'勝利結算%d.png'%n).convert('RGBA'));k=key(a);k[a[...,3]==0]=-1;S=segv(a,k);G[n]=(a,k,S);print(n,np.bincount(S.ravel()),flush=True)
    pickle.dump(G,open('vic.pkl','wb'));print(SH_[:30])
    from concurrent.futures import ProcessPoolExecutor
    I=[]
    for n in(1,2,3):
        a,k,S=G[n];V=cv[S];V[(S==0)&(a[...,3]<255)]=60;ln=np.isin(k,LN)&(S>0);V[ln]=V[ln]//2
        fr=frs(a);I.append(np.concatenate([V[y:y+FH,x:x+FW] for y,x in(fr[0],fr[9],fr[20],fr[33],fr[50])],1))
    Image.fromarray(np.concatenate(I,0)).save('vseg.png')

    sh=['Сакура','Императрица','Вампир','Золотая','Тень','Солнечный феникс','Звёздная бездна','Лунный фарфор','Ледяная','Кровавая роза'];o=Image.new('RGB',(1750,1800),(104,112,122))
    for i,d in enumerate(sh):
        n=1+i%2 if i<4 else 1;a,k,S=G[1+(i//5)];y,x=frs(a)[(i*7)%50];c=Image.fromarray(paintv(a,k,S,d)[y:y+FH,x:x+FW]);o.paste(c.resize((350,450)),((i%5)*350,(i//5)*450),c.resize((350,450)))
    o.crop((0,0,1750,900)).save('vp.png')

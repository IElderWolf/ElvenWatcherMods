from var import *
SKIP=lambda n:any(t in n for t in('受傷4','血量25','放傷害技能4','集氣4','勝利結算4','Elfgirl_win4'))
mint='d8fff0 8fe0cc 58ab9e 316a68 1a3b40';storm='8e98a8 565f70 3b4252 242935 13161d';navy='7c90c8 3f5290 2b3a6c 1b2546 0f1528';pat='a8e0cc 5aa890 3c7a6c 254d48 142c2c';ash='8d86a0 645e76 474256 2c2936 17151d'
NEWS={'Боевая':dict(D=V['C'][0],S=V['C'][1],G=V['C'][2],L=V['C'][3],K=V['C'][4]),
'Грозовой опал':dict(D=storm,S=storm,K=mint,G=mint,L='f0c8ff b98ad8 8a5fb0 543a74 2c1f40'),
'Лунный фарфор':dict(D='ffffff dfe6f2 b3bfd6 74819e 3f4960',K='ffffff dfe6f2 b3bfd6 74819e 3f4960',S=navy,G=navy,L='c8f0ea 7fc0bc 548f90 305a60 1a3338'),
'Медный рассвет':dict(D='ffd0a0 d8864c a55a30 683520 371b12',G='e8a070 b06438 84462a 542a1c 2b150f',K=pat,S=pat,L='ffe0c0 f0a878 c07850 7a4834 402620'),
'Тень':dict(S=ash,G=ash),
'Звёздная бездна':dict(G='f6f0ff c9bcec 9482c4 5b4d86 322a4e')}
FROM=dict(D=('Паладин','white'),K=('Паладин','white'),S=('Багровая','crimson'),G=('Вампир','silver'),L=('Боевая','lining'))
CV={n:{r:curve(SRC[FROM[r][1]],c) for r,c in q.items()} for n,q in NEWS.items()}
def png(a):
    b=io.BytesIO();Image.fromarray(a).save(b,'PNG',optimize=True);return b.getvalue()
def put2(n,base,I,R):
    o=base.astype(float).copy()
    for r,cv in CV[n].items():
        m=R[r]
        if m.any():o[m]=put(I[FROM[r][0]][m],cv)
    return np.clip(np.round(o),0,255).astype(np.uint8)
def sheet(src):
    A={n:dec(src(n)) for n in set(NEED)|set(NEWS)};I={n:A[n][...,:3] for n in NEED};R=regions(I);out={}
    for n in NEWS:
        a=A[n].copy()
        if a.shape!=A['Боевая'].shape:raise Exception('size '+n)
        a[...,:3]=put2(n,a[...,:3],I,R);out[n]=png(a)
    return out
def job(x):
    rel,k=x
    if k is None:return x,sheet(lambda n:open(D+rel.replace('%s',n,1),'rb').read())
    return x,sheet(lambda n:PK[rel][n][k])
ALL=list(dict.fromkeys(NEED+list(NEWS)));RELS=['HeroineOutfits/outfits/%s.outfit','MenuHeroine/redrawn/%s.outfit']
PK={rel:{n:rd(D+rel%n) for n in ALL} for rel in RELS}
if __name__=='__main__':
    from concurrent.futures import ProcessPoolExecutor
    J=[(rel,k) for rel in RELS for k in PK[rel]['Боевая'] if k!='#attacks' and not SKIP(k)]
    J+=[('HeroineOutfits/outfits/%s/'+f,None) for f in sorted(os.listdir(D+'HeroineOutfits/outfits/Боевая')) if not SKIP(f)]
    O={(rel,n):dict(PK[rel][n]) for rel in RELS for n in NEWS}
    with ProcessPoolExecutor(4) as X:
        for (rel,k),r in X.map(job,J):
            for n,b in r.items():
                if k is None:
                    f='out/'+rel.replace('%s',n,1);os.makedirs(os.path.dirname(f),exist_ok=True);open(f,'wb').write(b)
                else:
                    if k in O[rel,n]:O[rel,n][k]=b
                    else:print('absent',n,k)
    for n in NEWS:
        rel='MenuHeroine/redrawn/%s.attacks';f=D+rel%n
        if not os.path.exists(f):continue
        o=rd(f)
        for k in o:
            if SKIP(k):continue
            I={m:dec(open(D+'HeroineOutfits/outfits/%s/%s.png'%(m,k),'rb').read())[...,:3] for m in NEED};a=dec(o[k])
            if a.shape[:2]!=I['Боевая'].shape[:2]:print('size',n,k,a.shape);continue
            a[...,:3]=put2(n,a[...,:3],I,regions(I));o[k]=png(a)
        wr('out/'+rel%n,o);print('attacks',n,len(o))
    # tables of the attack drawings
    T={}
    for n in ALL:
        b=PK[RELS[0]][n].get('#attacks',b'');T[n]={struct.unpack_from('<iB',b,i):b[i+5:i+8] for i in range(0,len(b),8)}
    for n in NEWS:
        if not T[n]:print('no table',n);continue
        b=b''
        for k in sorted({q for m in NEED for q in T[m]}|set(T[n])):
            src=np.array([[k[0]>>16&255,k[0]>>8&255,k[0]&255]],np.uint8);I={m:(np.frombuffer(T[m][k],np.uint8)[None] if k in T[m] else src) for m in NEED};base=np.frombuffer(T[n][k],np.uint8)[None] if k in T[n] else src
            c=put2(n,base,I,regions(I))[0]
            if (c!=src[0]).any():b+=struct.pack('<iB',*k)+bytes(c)
        O[RELS[0],n]['#attacks']=b
    for (rel,n),o in O.items():
        f='out/'+rel.replace('%s',n,1);os.makedirs(os.path.dirname(f),exist_ok=True);wr(f,o)

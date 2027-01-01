from ov import *
for d in('Аметист','Вампир','Ледяная','Тень'):
    for n in('戰士血量100%','戰士血量75%','戰士血量50%'):
        g=orig(n);a=im(sheets(d)[0][n]).copy();m=im(MK[n]);q=(m[...,0]>0)&(g[...,3]>0)&(a[...,:3]!=g[...,:3]).any(2);a[q]=g[q];Image.fromarray(a).save('qa/lit/%s/%s.png'%(d,n),compress_level=9);print(d,n,int(q.sum()))
g=orig('LinaStand');m=im(MK['LinaStand'])[...,0]>0
for d in ALL:
    a=im(sheets(d)[0]['LinaStand']);v=np.abs(a[...,:3].astype(int)-g[...,:3]).max(2);q=m&(v>6);print(d,int(q.sum()),'>24:',int((q&(v>24)).sum()),end='; ')

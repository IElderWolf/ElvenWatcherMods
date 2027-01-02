import glob,os,numpy as np
from PIL import Image
from scipy import ndimage as N
S='/home/claude/elvenwatchermods/mods-source/SceneOutfits/assets/'
I=lambda p:np.array(Image.open(p).convert('RGBA'))
if __name__=='__main__':
  for o,ms in(('originals',('masks','fabric-masks')),('gallery-originals',('gallery-masks',))):
      for p in sorted(glob.glob(S+o+'/*.png')):
          n=os.path.basename(p);g=I(p);op=g[...,3]>0;r=[];M=I(S+ms[0]+'/'+n);F=I(S+'fabric-masks/'+n) if len(ms)>1 and os.path.exists(S+'fabric-masks/'+n) else None
          if len(ms)>1:C={'hair':(M[...,0]>=1)&(M[...,0]<=5),'cloth':M[...,1]>0,'armor':(M[...,2]&127)>0}
          else:C={'cloth':M[...,1]>0}
          if F is not None:C['fabric']=F[...,0]>0
          for k,m in C.items():
              m=m&op
              if not m.any():continue
              L,c=N.label(m,np.ones((3,3)));z=np.bincount(L.ravel())[1:]
              h=~m&op;H,hc=N.label(h);hz=np.bincount(H.ravel())[1:] # holes inside: tiny pieces of uncovered picture wrapped by the mask
              fill=N.binary_fill_holes(m)&h;FH,fc=N.label(fill);fz=np.bincount(FH.ravel())[1:] if fc else np.array([0])
              r.append('%s %dk islands<4px:%d/%d holes<6px:%d'%(k,m.sum()//1000,(z<4).sum(),c,((fz<6)&(fz>0)).sum()))
          print(n,'|',' ; '.join(r))

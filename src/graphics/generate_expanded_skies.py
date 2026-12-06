from pathlib import Path
import numpy as np
from PIL import Image,ImageOps
d=Path(__file__).resolve().parent
W,H=4096,2048
# Seamless spherical gradients. Clouds use periodic longitude and latitude noise;
# all longitudinal contributions vanish toward the poles.
lon=np.arange(W,dtype=np.float32)[None,:]*(2*np.pi/W)
lat=np.linspace(np.pi/2,-np.pi/2,H,dtype=np.float32)[:,None]
cl=np.maximum(np.cos(lat),0)
z=np.sin(lat)

def field(seed):
 r=np.random.default_rng(seed);out=np.zeros((H,W),np.float32)
 for j in range(1,12):
  k=int(r.integers(1,17));l=int(r.integers(1,13))
  out+=np.sin(k*lon+l*lat+r.uniform(0,6.28))*cl**.7*(1/(j**.75))
 return out
def mix(a,b,t):
 return np.array(a,dtype=np.float32)[None,None,:]+(np.array(b,dtype=np.float32)-a)[None,None,:]*t[...,None]
def make(i,top,horizon,bottom,cloud,sun=None,stars=False,seed=1):
 f=field(seed);f2=field(seed+78)
 t=np.clip(z,0,1)**.65
 sky=np.broadcast_to(mix(horizon,top,t),(H,W,3)).copy()
 low=np.clip(-z,0,1)**.7
 sky=sky*(1-low[...,None])+np.asarray(bottom)*low[...,None]
 opacity=np.clip((f+.23)*.52,0,.8)*np.exp(-((z-.27)/.49)**2)
 opacity*=np.clip(.76+.23*f2,.3,1)
 sky=sky*(1-opacity[...,None])+np.asarray(cloud)*opacity[...,None]
 if sun:
  angle,elev,col,radius,glow=sun
  dot=cl*np.cos(elev)*np.cos(lon-angle)+z*np.sin(elev)
  dist=np.arccos(np.clip(dot,-1,1))
  g=np.exp(-(dist/glow)**2)*.48+np.exp(-(dist/(glow*.24))**2)*.33
  sky=sky*(1-g[...,None])+np.asarray(col)*g[...,None]
  disc=np.clip((radius-dist)*1300,0,1)
  sky=sky*(1-disc[...,None])+np.asarray(col)*disc[...,None]
 if stars:
  r=np.random.default_rng(seed+108)
  for _ in range(9500):
   y=int(r.integers(3,int(H*.68)));x=int(r.integers(0,W));v=float(r.uniform(40,215))*(1-.55*float(opacity[y,x]))
   sky[y,x]=np.minimum(255,sky[y,x]+v)
   if v>175 and y>1:
    for dy,dx in [(0,1),(0,-1),(1,0),(-1,0)]:sky[y+dy,(x+dx)%W]=np.minimum(255,sky[y+dy,(x+dx)%W]+v*.28)
 im=Image.fromarray(np.clip(sky,0,255).astype(np.uint8),'RGB')
 im.save(d/'SkyPresets'/f'{i}.jpg',quality=91,subsampling=0,optimize=True)
 ImageOps.fit(im,(740,416),method=Image.Resampling.LANCZOS,centering=(.5,.46)).save(d/'SkyUI'/f'thumb{i}.png',optimize=True)
 print(i,flush=True)
make(8,(44,119,196),(168,217,246),(57,97,141),(245,249,255),sun=(3.14,.76,(255,251,223),.014,.19),seed=38)
make(9,(59,87,145),(255,159,96),(69,54,83),(255,206,153),sun=(3.14,.065,(255,238,166),.019,.39),seed=42)
make(10,(52,48,113),(235,101,135),(49,36,76),(251,154,189),sun=(3.14,.05,(255,212,183),.017,.32),seed=94)
make(11,(104,119,137),(196,205,211),(89,109,128),(213,221,226),seed=77)
make(12,(5,12,33),(30,52,89),(7,14,31),(61,90,126),sun=(3.14,.48,(233,245,255),.023,.14),stars=True,seed=88)
make(13,(12,33,38),(15,53,48),(5,15,28),(29,145,111),stars=True,seed=121)
make(14,(40,22,44),(77,40,41),(14,13,29),(221,122,62),stars=True,seed=156)
make(15,(22,30,93),(107,70,141),(24,19,62),(138,123,231),stars=True,seed=167)

from pathlib import Path
from PIL import Image,ImageOps,ImageDraw
d=Path(r'E:\Jibbers-Launcher\release-engineering\playtest-skybox')
a=d/'SkyUI';a.mkdir(exist_ok=True)
for i in range(1,8):
 im=Image.open(d/'SkyPresets'/f'{i}.jpg').convert('RGB');im=ImageOps.fit(im,(740,416),method=Image.Resampling.LANCZOS,centering=(.5,.46));im.save(a/f'thumb{i}.png',optimize=True)
for name,top,bottom in [('thumb0',(64,125,173),(16,30,57)),('custom',(42,31,80),(12,16,34))]:
 im=Image.new('RGB',(740,416));draw=ImageDraw.Draw(im)
 for y in range(416):
  t=y/415;draw.line((0,y,740,y),fill=tuple(int(a+(b-a)*t) for a,b in zip(top,bottom)))
 if name=='thumb0':
  draw.polygon([(0,330),(160,178),(230,263),(340,146),(440,260),(533,193),(740,345),(740,416),(0,416)],fill=(36,61,83));draw.polygon([(0,370),(190,235),(260,310),(390,225),(520,335),(645,240),(740,350),(740,416),(0,416)],fill=(19,37,59));draw.polygon([(105,230),(160,178),(206,236),(160,216),(147,238)],fill=(208,229,240));draw.polygon([(292,206),(340,146),(386,205),(338,186),(320,209)],fill=(208,229,240))
 else:
  draw.rounded_rectangle((298,138,442,278),radius=18,outline=(164,145,238),width=5);draw.ellipse((323,163,351,191),fill=(164,145,238));draw.line((310,260,355,214,383,241,417,197,432,214),fill=(164,145,238),width=6)
 im.save(a/f'{name}.png',optimize=True)
im=Image.new('RGBA',(96,96));ImageDraw.Draw(im).rounded_rectangle((0,0,95,95),radius=12,fill='white');im.save(a/'rounded.png')
p=d/'SkyPlugin.cs';s=p.read_text(encoding='utf-8-sig').replace('"0.1.1")','"0.2.0")').replace('internal sealed class SkyController','internal sealed partial class SkyController').replace('Text? title,rows,footer;','').replace('0x52};','0x52,0x1B};')
start=s.index(' Text Label(');end=s.index(' internal void LateUpdate()',start);s=s[:start]+s[end:]
s=s.replace('internal void LeaveScene(){Clear();open=false;wasForeground=false;if(canvas!=null)Object.Destroy(canvas);canvas=panel=null;title=rows=footer=null;}','internal void LeaveScene(){Clear();DisposeStudio();wasForeground=false;}')
s=s.replace('   Clear();failed=false;pref.Choice=', '   int next=i<Names.Length?i:Names.Length;string file=i<Names.Length?"":custom[i-Names.Length];if(!failed&&next==pref.Choice&&file==pref.Custom&&pref.Scene==SceneKey()&&appliedChoice==next)return;\n   Clear();failed=false;pref.Choice=')
s=s.replace('if(open)Paint();','if(open){RefreshTiles();Paint();}')
s=s.replace('string status="Select a sky, then Enter. Map default restores native sky.";','string status="Choose a panorama to change your sky instantly.";')
p.write_bytes(s.encode('utf8'))
p=d/'PlaytestSkybox.csproj';s=p.read_text(encoding='utf-8-sig').replace('<Compile Include="SkyPlugin.cs"/>','<Compile Include="SkyPlugin.cs"/><Compile Include="SkyStudio.cs"/><EmbeddedResource Include="SkyUI/*.png"><LogicalName>JibbersSkyUI.%(Filename).png</LogicalName></EmbeddedResource>');p.write_bytes(s.encode('utf8'))

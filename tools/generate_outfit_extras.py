from pathlib import Path
import generate_outfits as g
folder=g.root/'outfits/Боевая'
for p in sorted(folder.glob('*.png')):
 render=g.prepare(p.stem,p.read_bytes())
 for name in g.designs:
  out=g.out/name;out.mkdir(exist_ok=True)
  (out/p.name).write_bytes(render(name))
 print(p.name,flush=True)
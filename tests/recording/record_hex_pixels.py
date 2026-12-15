"""Records results from the Python game for the C# tests.
Hex pixel functions, which the parity export leaves out.

Run from the project folder:
  python tests/recording/record_hex_pixels.py reference/python tests/FootballGame.Tests/Data/hex_pixels.json
"""
import sys, json, random
sys.dont_write_bytecode=True
sys.path.insert(0, sys.argv[1])
import hex_math as h
rng=random.Random(3)
layouts=[(1,0,(0,0)),(30,4,(0,0)),(30,4,(123.5,-40.25)),(17.3,2.5,(400,300))]
out={"hex_to_pixel":[],"pixel_to_hex":[],"hex_corners":[],"point_in_hex":[]}
for size,gap,o in layouts:
    L=[size,gap,list(o)]
    for q,r in [(0,0),(-2,3),(8,3),(-5,-3),(4,-1),(12,9)]:
        out["hex_to_pixel"].append([[q,r],L,list(h.hex_to_pixel(q,r,size,gap,o))])
    for _ in range(40):
        c=(rng.randint(-5,12),rng.randint(-3,9)); x,y=h.hex_to_pixel(*c,size,gap,o)
        p=(x+rng.uniform(-1.1,1.1)*size,y+rng.uniform(-1.1,1.1)*size)
        out["pixel_to_hex"].append([list(p),L,list(h.pixel_to_hex(*p,size,gap,o))])
        out["point_in_hex"].append([list(p),[x,y],size,h.point_in_hex(p,(x,y),size)])
    out["hex_corners"].append([list(o),size,[list(p) for p in h.hex_corners(o,size)]])
json.dump(out,open(sys.argv[2],"w",newline="\n"),separators=(",",":"))
print({k:len(v) for k,v in out.items()}, sum(x[3] for x in out["point_in_hex"]))

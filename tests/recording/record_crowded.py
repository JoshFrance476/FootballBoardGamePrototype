"""Records results from the Python game for the C# tests.
Random positions with players packed together and unusual actions, in the parity export's format.

Run from the project folder:
  python tests/recording/record_crowded.py reference/python tests/FootballGame.Tests/Data/crowded.json 40 1
"""
import sys, json, os, random
sys.dont_write_bytecode=True
ref,out,count,seed=sys.argv[1],sys.argv[2],int(sys.argv[3]),int(sys.argv[4])
sys.path[:0]=[ref,os.path.join(ref,"tools")]
import export_parity as ep
import ai
from actions import validate_config
from board import Board
from game import Game
from player import Player
config=ep.config
config.ACTIONS.update({
 "long run":{"self":[(2,1),(3,-1),(3,0),(1,2),(2,-3),(-1,2),(1,-2),(-1,-1),(3,-3),(4,-2)],"face_movement":True},
 "long dribble":{"self":[(2,1),(3,-1),(3,0),(1,2),(2,-3),(-1,2),(1,-2),(4,-2)],"ball":"with_player"},
 "hurdle":{"requires":["possession"],"self":[(2,0),(2,-1),(1,1),(3,-1)],"ball":"with_player","lofted":True},
 "dribble and shoot":{"requires":["possession"],"self":[(1,0),(2,-1),(1,1),(2,0)],"ball":"with_player","shoot":True},
 "turn pass":{"requires":["possession"],"ball":[(3,-1),(2,1),(4,0),(3,0),(1,2),(1,-2),(4,-2)],"turn":True},
 "fixed pass":{"requires":["possession"],"ball":(3,-1)},
 "run and lob":{"requires":["possession"],"self":(1,1),"ball":[(4,-2),(3,1),(0,1)],"lofted":True},
 "shove and turn":{"shove":True,"turn":True},
 "plain shove":{"shove":True},
 "run off":{"self":(2,-1),"turn":True},
 "straight up or down":{"self":[(2,-4),(-2,4)]},
 "keeper run":{"requires":["goalkeeper"],"self":[(1,0),(2,-1)]},
})
config.TACKLE_CHANCE={"front":0.8,"behind":0.35}
config.SHOT_CHANCE={1:1.0,2:0.6,3:0.3,4:0.125}
config.START_POSSESSION_ACTIONS=2; config.TACKLE_POSSESSION_ACTIONS=3
ep.settings.assign_numbers(); validate_config()
extra=random.Random(seed+1000)
def other_scores(g):
    """The evaluation with other scores, scores when the search started, turn limits and AI
    settings, and at full time. [score, start, over, limit, progress stop, weights left out, values]"""
    rows=[]
    optional=sorted(ai.AI_WEIGHT_DEFAULTS); weights=config.AI_WEIGHTS
    for over in (False,False,False,True):
        score=[extra.randrange(4),extra.randrange(4)]; start=[extra.randrange(s+1) for s in score]
        limit=extra.choice([30,40,None]); config.AI_PROGRESS_STOP=extra.choice([None,1,3,6,40])
        out=[w for w in optional if extra.random()<0.3]
        config.AI_WEIGHTS={k:v for k,v in weights.items() if k not in out}
        was=dict(g.score),g.over,g.turn_limit
        g.score,g.over,g.turn_limit={0:score[0],1:score[1]},over,limit
        rows.append([score,start,over,limit,config.AI_PROGRESS_STOP,out,[ai.evaluate(g,t,{0:start[0],1:start[1]}) for t in (0,1)]])
        g.score,g.over,g.turn_limit=was
    config.AI_PROGRESS_STOP=None; config.AI_WEIGHTS=weights
    return rows
rng=random.Random(seed); names=sorted(config.ACTIONS); positions=[]
for n in range(count):
    g=Game(Board(config.BOARD_COLS,config.BOARD_ROWS))
    for t in g.board: t.player=None
    # Squeeze everyone into part of the pitch, so routes cross players
    centre=rng.choice(list(g.board.tiles)); near=sorted(g.board.tiles,key=lambda c:(ep.hex_math.hex_distance(c,centre),c))
    spots=rng.sample(near[:rng.choice([14,20,30,50])],12)
    for i,c in enumerate(spots):
        g.board.tiles[c].player=Player(i%2,rng.sample(names,4),rng.choice([0,3]),"goalkeeper" if i<2 else "outfield",i+1)
    # a keeper on or by their line now and then, so saves happen
    for k in (0,1):
        box=[c for c in g.board.tiles if g.board.in_box(c,k) and g.board.tiles[c].player is None]
        if box and rng.random()<0.6:
            c=rng.choice(box); g.board.move_player(g.board.tiles[spots[k]],g.board.tiles[c]); spots[k]=c
    g.active_team=rng.randrange(2); g.actions_remaining=rng.choice([0,1,2,2]); g.turn_number=rng.choice([1,12,29,30]); 
    g.board.ball=rng.choice(spots) if rng.random()<0.85 else rng.choice(near[:30])
    T=g.board.tiles
    def put(c,team,actions,facing):
        """The last player of a team, moved to c (anyone there is taken off)."""
        old=next(t for t in reversed(list(T.values())) if t.player and t.player.team==team and t.coord!=c and t.coord not in kept)
        p=old.player; old.player=None
        T[c].player=p; p.actions=actions; p.facing=facing; kept.add(c)
    kept=set()
    if n%4==0:      # a runner four rows from their end tile, the opposing carrier exactly between
        a=rng.choice([c for c in T if (c[0]+2,c[1]-4) in T and (c[0]+1,c[1]-2) in T]); m=(a[0]+1,a[1]-2); e=(a[0]+2,a[1]-4)
        if rng.random()<.5: a,e=e,a
        for q in (-1,0,1):
            for r in (-1,0,1):
                if (m[0]+q,m[1]+r) in T and rng.random()<.8 and T[(m[0]+q,m[1]+r)].player and (m[0]+q,m[1]+r)!=m: T[(m[0]+q,m[1]+r)].player=None
        T[e].player=None
        put(a,g.active_team,["straight up or down","long run"],rng.choice([0,3])); put(m,1-g.active_team,["pass"],rng.choice([0,3]))
        g.board.ball=m; g.actions_remaining=2
    if n%4==1:      # a carrier in shooting range with an opponent next to them
        goal=g.board.goal_attacked_by(g.active_team)
        c=rng.choice([c for c in T if 2<=ep.hex_math.hex_distance(c,goal)<=4])
        o=rng.choice([x for x in ep.hex_math.neighbours(c) if x in T and x!=goal])
        put(c,g.active_team,["dribble and shoot","shoot"],rng.choice([0,3])); put(o,1-g.active_team,["pass"],rng.choice([0,3]))
        g.board.ball=c; g.actions_remaining=1
    own=[t.coord for t in g.own_tiles()]
    g.had_ball=set(rng.sample(own,min(len(own),rng.randrange(3)))); g.stepped=set(rng.sample(own,min(len(own),rng.randrange(4))))
    g.last_actions={c:rng.choice(names) for c in rng.sample(own,min(len(own),rng.randrange(3)))}
    positions.append(ep.position_json(g))
    positions[-1]["scores"]=other_scores(g)
json.dump({"settings":ep.settings_json(),"games":[],"positions":positions},open(out,"w",newline="\n"),separators=(",",":"))
print(len(positions),"positions",os.path.getsize(out)//1024,"KB")

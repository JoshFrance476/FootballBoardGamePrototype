"""Records results from the Python game for the C# tests.
Selecting, clicks, tooltips and the action builder, which the parity export leaves out.

Run from the project folder:
  python tests/recording/record_selection.py reference/python reference/export tests/FootballGame.Tests/Data/selection.json
"""
import sys, json, os, random, itertools
sys.dont_write_bytecode=True
ref,exp,out=sys.argv[1:4]
sys.path[:0]=[ref,os.path.join(ref,"tools")]
import export_parity as ep
import actions as A
from board import Board
from game import Game
from player import Player
config=ep.config
c=ep.coord; cs=lambda xs:[c(x) for x in xs]
def load(s,roll):
    g=Game(Board(config.BOARD_COLS,config.BOARD_ROWS),roll=roll)
    for t in g.board: t.player=None
    for p in s["players"]:
        g.board.tiles[(p["q"],p["r"])].player=Player(p["team"],p["actions"],p["facing"],p["role"],p["number"])
    g.board.ball=tuple(s["ball"]); g.score=dict(enumerate(s["score"])); g.active_team=s["team"]
    g.turn_number=s["turn"]; g.actions_remaining=s["actions_remaining"]; g.over=s["over"]; g.turn_limit=s["turn_limit"]
    g.had_ball={tuple(x) for x in s["had_ball"]}; g.stepped={tuple(x) for x in s["stepped"]}
    g.last_actions={(q,r):n for q,r,n in s["last_actions"]}
    assert ep.state(g,True)==s
    return g
def route(r): return None if r is None else {k:cs(v) for k,v in r.items()}
def hover(g,targets):
    rows=[]
    for t in targets:
        g.hover_tile=t; rows.append([c(t),g.hover_chances(),route(g.hover_route())])
    g.hover_tile=None
    return rows
result={"scenarios":{}}
for name,setup,_ in ep.SCENARIOS:
    data=json.load(open(os.path.join(exp,"parity",name+".json")))
    saved=ep.snapshot_config()
    setup(); ep.settings.assign_numbers()
    assert ep.settings_json()==data["settings"]
    hov=[]; clicks=[]
    for i in range(0,len(data["positions"]),6):
        s=data["positions"][i]["state"]; g=load(s,None); players=[]
        for tile in [t for t in g.board if t.player]:
            g.selected=tile; g.action=None; g.hover_action=None
            row={"at":c(tile.coord),"status":g.status,"opponent":g.viewing_opponent,"steps":hover(g,g.selected_step_targets),"actions":[]}
            for n in g.available_actions:
                g.hover_action=n
                row["actions"].append([n,g.status,g.preview_usable,hover(g,list(g.preview_options))])
            players.append(row)
        hov.append({"position":i,"result_text":g.result_text(),"steps_left":g.steps_left(),"turns_left":g.turns_left(),"players":players})
    for i in range(3,len(data["positions"]),12):
        rng=random.Random(i); rolls=[rng.random() for _ in range(300)]
        g=load(data["positions"][i]["state"],iter(rolls).__next__); log=[]
        for _ in range(60):
            k=rng.random(); act=g.available_actions
            if k<0.4 and act: e=["action",rng.choice([a for a in act if g.can_use(a)] or act)]; g.choose_action(e[1])
            elif k<0.65 and (g.targets or g.selected_step_targets):
                e=["click",c(rng.choice(g.targets or g.selected_step_targets))]; g.click(g.board.get(tuple(e[1])))
            elif k<0.93:
                pool=[t for t in g.board if t.player] if rng.random()<0.8 else list(g.board)
                e=["click",c(rng.choice(pool).coord)]; g.click(g.board.get(tuple(e[1])))
            elif k<0.95: e=["off",None]; g.click(None)
            else: e=["end",None]; g.end_turn()
            log.append([e,None if g.selected is None else c(g.selected.coord),g.action,g.status,c(g.board.ball),g.actions_remaining,g.turn_number])
        clicks.append({"position":i,"rolls":rolls,"events":log,"final":ep.state(g)})
    result["scenarios"][name]={"hover":hov,"clicks":clicks}
    ep.restore_config(saved)
T=A.BUILD_TYPES; building=[]
for n in range(len(T)+1):
    for combo in itertools.combinations(T,n):
        a=A.build_action(combo)
        building.append([list(combo),{t:A.type_blocked(combo,t) for t in T},ep.plain(a),A.auto_tags(a)])
result["building"]=building
result["tags"]={n:A.action_tags(n) for n in config.ACTIONS}
json.dump(result,open(out,"w",newline="\n"),separators=(",",":"))
for k,v in result["scenarios"].items(): print(k,len(v["hover"]),len(v["clicks"]),sum(1 for x in v["clicks"] for e in x["events"] if e[2]), sum(r[2] is not None for h in v["hover"] for p in h["players"] for a in p["actions"] for r in a[3]))

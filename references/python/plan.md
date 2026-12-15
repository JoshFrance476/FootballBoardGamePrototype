# Game Progression

## Match Rewards
There should be no 'metaprogress' in the game. They way you improve is by swapping in actions/players that
work well together to develop and strengthen strategies. No action or player is inherently better than others.
There should be no other rewards than new players/actions - no currency gain or xp. 

## Who you play
Instead of replicating the football league system (that has been done many times), I think a more engaging system
would be based off of the boxing ranking system. The player starts at the bottom of a ranking of say 100 teams and chooses
teams to play against. This works similar to an elo system, where beating higher ranking teams will increase your own 
ranking by more than beating a lower ranking team. Your goal is to reach #1 ranking. This would introduce interesting
strategic decisions for the player to make and let the player choose their own rate of progress depending on their 
judgement of how strong their team is compared to other teams. The player should be able to view any teams players and actions
before challenging them, so they could pick out teams they think they can beat on tactics. 

If rewards are the same, what is stopping the player from 'farming' wins from low rank teams to gain actions to then play directly against #1 ranking? 
*Maybe you can only challenge teams higher in the rankings than you.*

How do we set the difficulty of AI opponents?
*I will have to test the AI algorithm to see if thinking times have a reliable effect on AI strength. I imagine I will have to devise a system*
*to give AI teams different types of action sets to suit certain playstyles and with varying degrees of effectiveness.*
*One element that makes Battle Brothers difficult but engaging is the different types of enemies that have different strengths and counters*
*This forces the player to have to constantly adapt to their opponents and encourages building a diverse squad with units meant for specific
strategies and counters. I could emulate this idea by giving AI opponents strong action sets that combine well together and are difficult to
stop if you don't have the right kinds of actions to counter them. 

## Brainstorming

Upgrading actions to unlock extra locations?
Combining actions? - One of each category? moving + passing, shooting

What if the user progresses by building the players themself, choosing specific actions (1-2 tile locations) to make them the optimal
player for their position. The game almost becomes a deckbuilder. 

Although would that not encourage very repetitive combinations of moves?

Tackling by moving shouldn't just be moving from adjacent to adjacent, it should include the tiles the action crosses, however, the rule
should be that if there is a possible shortest path that doesn't intersect with the player in possession then it does not count as a tackle,
it has to intersect with no alternative route.
Although, does that not turn sprint into a guaranteed tackle? - Yes, but if the tackle fails then that player is out of position so it is a risk. 
Should be the same for passing but opposite - if there is a route that isn't intercepted that should be chosen.

Should players have several base actions to prevent them from not being able to do something simple? Move, pass, shoot

A chess-like football board game with deckbuilding mechanics.
Emulating football by combining chess with deckbuilding mechanics.

Offside mechanic?

There needs to be a solution to being able to entirely block tackles by surrounding the player in posession with other players or sitting next to the
edge of the pitch. - a 'shove' mechanic that moves the target player forward and an opposition player back one tile if the tile behind is clear?

Lobbing and goalkeeper need to be nerfed - it is too easy to convert gk possession in to a shot by combining a dropkick and lob if 
players are spread out. Lobbing could have a probability of 'missing' and landing on an adjacent tile instead of the destination - would
add risk to lobs and would disencourage lobbing to players adjacent to opponents. 

Moves over one tile away should pick up an empty ball if the move interceptes it. For example, if a player is adjacent to the ball,
a sprint move in that direction should pick up the ball. This should create the opporutnity for interesting throughballs. 

The attacker has the initiative but there is always a probability that things go wrong. The defenders job is to increase that probability. 

Ideas for mechanics:

Left/Right footed - decides which direction actions go - specific actions go against the direction
Offsides.

Pass (ground ball to a tile)

Short pass / Side-foot – one or two tiles, any direction
Through ball – long and straight ahead, into space
Driven pass – long, flat and fast in a straight line
Square pass – sideways only
Back pass – backwards only
Wall pass / One-two – pass and run forward (pass + move)
Lay-off – a short pass back or sideways to a close teammate
Diagonal ball – long, angled across the pitch
Outside-of-the-boot / Trivela – curls sideways at range
Switch of play – very long and sideways, flank to flank
Cut-back – short and backwards from wide areas
Flick-on – one tile onwards in the way the player faces
Rabona – a backwards or sideways pass with a flourish
No-look pass – sideways or diagonal, a little longer

Lob (lofted ball)

Chip – short and lofted over a nearby opponent
Long ball / Hoof – very long and lofted forward
Clearance – long lofted ball out of defence
Scoop – a short, high lift
Dink – a gentle, short lofted ball
Lofted through ball – long and lofted, straight ahead
Crossfield ball – long lofted switch
Whipped cross – lofted ball from wide into the box
Punt – a long keeper kick
Goal kick – a long keeper kick from the own box
Bicycle kick / Overhead flick – lofted backwards
Rainbow flick – lofted over the player's own head, forwards
Header – a short lofted flick-on

Dribble (moves with the ball)

Close control / Carry – one or two tiles
Knock-on / Push and run – long and straight ahead
Drop of the shoulder – a diagonal side-step
Step-over – sideways
Cruyff turn – a backwards hook (turn)
Drag-back – one tile backwards
Elastico / Flip-flap – a sharp sideways cut
Nutmeg – straight past an opponent
Roulette / Marseille turn – a spin, so it ends facing the same way
La Croqueta – a quick sideways shuffle
Chop – a sharp angle change
Body feint – a short diagonal
Burst / Surge – long and forward
Slalom – zig-zags forward

Move (without the ball)

Jog – short, any direction
Overlap – long run down the flank
Underlap – an inside run
Diagonal run – angled forward
Check back / Show – step backwards to receive
Peel off – a sideways drift
Track back – long and backwards
Press – forward towards the ball
Cover – sideways or backwards
Drop deep – far backwards
Make a run / Run in behind – long and straight forward
Back-pedal – backwards while still facing forward
Lunge / Dive – one long step

Shoot

Placed shot / Finesse shot – accurate
Power shot / Drive – long range
Volley / Half-volley
Toe-poke – close range, quick
Chip shot / Lob shot
Curler
Header
Tap-in – very close only
Snapshot – quick, no setup
Long shot / Screamer
Penalty-style strike
Knuckleball
Scissor kick / Bicycle kick

Shove (physical, without the ball)

Shoulder charge
Barge
Block
Body check
Push-off
Jostle
Hold-up / Pin
Bump
Box out

Turn

Pivot
About-turn
Spin
Swivel
Half-turn – turns with a small move
Open up the body
Turn and run – you already have this; variations could be Turn and burst or Turn and chip

Shield

Hold-up play – shield without moving
Back into – shield and step backwards
Screen the ball
Protect – shield sideways
Arm bar
Ride the challenge
Shepherd – shield and drift sideways

Mixed tags (some combinations that fit the system)

Give-and-go (pass + move)
Chip and chase (lob + move)
Drag-back and pass (dribble + pass)
Spin and shoot (turn + shoot)
Shrug off (shield + dribble)
Shoulder and go (shove + move)
Turn and hit (turn + shoot)
Shield and turn (shield + turn)
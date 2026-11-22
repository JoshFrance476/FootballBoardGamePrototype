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

Todo:
Show action probabilities for the specific tile being hovered over when 'aiming'.

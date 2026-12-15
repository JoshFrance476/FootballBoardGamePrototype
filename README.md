## A WIP chess-like football board game

Disclaimer: 100% AI-coded. I have barely even looked at the codebase myself, but so is the future of SWE. 
The game idea and mechanics are my work, and I have closely guided the AI (Claude Opus 5.5) to bring it to life. 
The pixelated graphics (pitch, players, ball etc) are my work, made in my 'Pixel Art Editor' software - also public on GitHub (Also AI-coded). 
All menu layouts are AI designed. 
The reason for the flat file structure is so I can easily ctrl-c ctrl-v updated ai-generated files in. 

A 5v5 football board game. You play against a computer opponent (a minimax algorithm with a hand-written evaluation function).
Each player has a selection of actions (passing, lobbing, dribbling, moving, shoving, shooting). 
The side in possession can make two actions per turn, whilst the side out of possession makes one.
A match lasts 30 turns. 

In the campaign, you start at the bottom of a ranking.
By challenging teams above you, you can climb the rankings.
Every win rewards you with a random action that you can assign to any of your players.
More actions allow for better strategies and more dynamic players, making your team stronger.
Achieving #1 in the ranking promotes you to the next ranking, where teams are stronger (they have more actions themselves).

https://github.com/user-attachments/assets/a32ff2b6-7c6e-4cca-a785-c27245c4e63d

![match_start_screenshot](screenshots/match_start_screenshot.png)

![match screenshot](screenshots/match_screenshot.png)

![quickplay screenshot](screenshots/quickplay_screenshot.png)

![formation screenshot](screenshots/formation_screenshot.png)

![actions screenshot](screenshots/actions_screenshot.png)

![campaign screenshot](screenshots/campaign_screenshot.png)

![rules screenshot](screenshots/rules_screenshot.png)

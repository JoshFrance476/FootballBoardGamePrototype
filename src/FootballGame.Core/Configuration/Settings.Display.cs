namespace FootballGame.Core;

/// <summary>Sizes, colours and other display settings.</summary>
public sealed partial class Settings
{
    // --- The screen ---
    //
    // Menus are laid out for ScreenSize and enlarged to fit the window. The match
    // is drawn at full size: the positions and sizes below are for ScreenSize, and
    // the match makes them bigger.

    public Pair ScreenSize { get; set; }
    public bool Fullscreen { get; set; }

    // How big the match's UI is drawn, for a 1080-pixel-high screen (in proportion
    // on others). The pitch art gets the biggest whole-number scale that fits with
    // the UI at the minimum; the UI gets the room left, up to the maximum.
    public double MatchUiScale { get; set; }
    public double MatchUiMinScale { get; set; }

    /// <summary>Whose turn it is and what's left; the status message follows it.</summary>
    public Pair UiPosition { get; set; }
    /// <summary>The score, centred across the top of the screen.</summary>
    public int ScoreY { get; set; }

    public string FontName { get; set; } = null!;
    public int FontSize { get; set; }
    public int TooltipFontSize { get; set; }

    // --- Buttons ---

    /// <summary>Width and height. Buttons get narrower if a row has too many to fit.</summary>
    public Pair ButtonSize { get; set; }
    /// <summary>Space between buttons.</summary>
    public int ButtonGap { get; set; }
    /// <summary>Space between the buttons and the screen's edges.</summary>
    public int ButtonMargin { get; set; }
    /// <summary>Also used for the score and status message.</summary>
    public int ButtonFontSize { get; set; }
    /// <summary>Corner rounding.</summary>
    public int ButtonRadius { get; set; }
    /// <summary>Minimum space between a button's label and its edge.</summary>
    public int ButtonPadding { get; set; }

    // --- Sprites ---

    /// <summary>Draw the art in the assets folder. It's drawn for one pitch; on any other
    /// the coloured hexes are used instead.</summary>
    public bool UseSprites { get; set; }
    /// <summary>The biggest whole-number scale to draw the art at. Null ("auto" in the file)
    /// is the biggest that fits the window.</summary>
    [System.Text.Json.Serialization.JsonConverter(typeof(AutoScaleConverter))]
    public int? SpriteScale { get; set; }
    /// <summary>Draw the hex grid's lines on the pitch art.</summary>
    public bool ShowGrid { get; set; }
    // --- Animations (the Polish panel) ---

    /// <summary>Move the ball smoothly when it's passed.</summary>
    public bool BallPassAnimation { get; set; }
    /// <summary>How fast, in tiles a second on average: it starts faster and slows down.</summary>
    public double BallPassSpeed { get; set; }
    /// <summary>How many times the ball turns round for each tile it goes, about: each pass is rounded to whole
    /// turns. 0 = it doesn't.</summary>
    public double BallPassSpin { get; set; }
    /// <summary>Move lofted balls (lobs, crosses...) smoothly, in an arc.</summary>
    public bool BallLobAnimation { get; set; }
    /// <summary>How fast, in tiles a second along the ground. It's the same all the way.</summary>
    public double BallLobSpeed { get; set; }
    /// <summary>How high the middle of the arc is for each tile the ball goes, in the art's pixels.</summary>
    public double BallLobHeight { get; set; }
    /// <summary>Move shots smoothly.</summary>
    public bool BallShotAnimation { get; set; }
    /// <summary>How fast, in tiles a second on average, like BallPassSpeed.</summary>
    public double BallShotSpeed { get; set; }
    /// <summary>How far above the ground shots aim, in the art's pixels. Misses go over the bar instead.</summary>
    public double BallShotHeight { get; set; }
    /// <summary>How many seconds the ball lies in the goal before everyone's shown back at kick-off.</summary>
    public double BallShotDelay { get; set; }
    /// <summary>How many seconds the ball is out of sight after a miss, before it's shown on the goal's tile.</summary>
    public double BallShotMissDelay { get; set; }
    /// <summary>Slide players to where they move to.</summary>
    public bool PlayerMoveAnimation { get; set; }
    /// <summary>How fast, in tiles a second. It's the same all the way.</summary>
    public double PlayerMoveSpeed { get; set; }

    // --- The goals and corner posts (the Polish panel) ---
    // In the art's pixels. A player is about 46 high.

    /// <summary>How high the bar is.</summary>
    public double GoalHeight { get; set; }
    /// <summary>From one post to the other.</summary>
    public double GoalWidth { get; set; }
    /// <summary>How far the net goes straight back from the bar before it slopes down to the edge of the grass.</summary>
    public double GoalNetTop { get; set; }
    /// <summary>How thick the posts and bar are.</summary>
    public double GoalThickness { get; set; }

    /// <summary>How high the corner posts are.</summary>
    public double CornerHeight { get; set; }
    public double CornerThickness { get; set; }
    /// <summary>How long their flags are. 0 = they don't have any.</summary>
    public double CornerFlag { get; set; }

    // --- Coloured hexes ---

    /// <summary>Centre-to-corner radius of each hex (smaller if the pitch wouldn't fit).</summary>
    public int HexSize { get; set; }
    /// <summary>Gap between neighbouring hexes' edges (0 = touching).</summary>
    public int HexGap { get; set; }
    public int BallRadius { get; set; }
    /// <summary>Default tile border thickness.</summary>
    public int BorderWidth { get; set; }
    public int SelectedBorderWidth { get; set; }
    public int StepTargetWidth { get; set; }
    /// <summary>Shirt number height compared with the tile's radius.</summary>
    public double PlayerNumberScale { get; set; }

    // The facing marker is a small triangle pointing the way the player faces.
    // Distances are from the tile's centre.
    /// <summary>How far out the point is.</summary>
    public int FacingTip { get; set; }
    /// <summary>How far out the flat back edge is.</summary>
    public int FacingBase { get; set; }
    /// <summary>Half the width of the back edge.</summary>
    public int FacingHalfWidth { get; set; }

    // --- Previews, shown while choosing where an action goes ---

    /// <summary>Outline thickness of the ball's preview position.</summary>
    public int PreviewBallWidth { get; set; }
    /// <summary>How far inside the tile's edge the player's preview outline sits.</summary>
    public int PreviewPlayerInset { get; set; }
    public int PreviewPlayerWidth { get; set; }
    /// <summary>How see-through the hovered route's highlights are (0-255).</summary>
    public int RouteWashAlpha { get; set; }

    // --- Full time ---

    public Pair FullTimePanelSize { get; set; }
    /// <summary>Dims the board (with alpha).</summary>
    public Colour FullTimeShade { get; set; }
    public Colour FullTimePanelColour { get; set; }

    // --- The palette ---

    public Colour PitchGreen { get; set; }
    public Colour White { get; set; }
    public Colour Black { get; set; }
    public Colour Blue { get; set; }
    public Colour Red { get; set; }
    public Colour Yellow { get; set; }
    public Colour DarkGrey { get; set; }
    public Colour LightGrey { get; set; }
    public Colour MidGrey { get; set; }
    public Colour LightBlue { get; set; }
    public Colour LightRed { get; set; }

    // --- What each thing is coloured ---

    public Colour BackgroundColour { get; set; }
    /// <summary>Writing on the background and panels.</summary>
    public Colour TextColour { get; set; }
    /// <summary>Hints and greyed-out labels.</summary>
    public Colour FaintTextColour { get; set; }
    public Colour ErrorColour { get; set; }
    /// <summary>Inside a text box.</summary>
    public Colour InputColour { get; set; }
    /// <summary>Every other row of the rankings table.</summary>
    public Colour StripeColour { get; set; }
    /// <summary>Your row in the rankings table.</summary>
    public Colour HighlightRowColour { get; set; }
    public Colour TooltipBorderColour { get; set; }

    public Colour ButtonColour { get; set; }
    public Colour ButtonTextColour { get; set; }
    /// <summary>The action currently being aimed.</summary>
    public Colour ButtonActiveColour { get; set; }
    public Colour ButtonActiveTextColour { get; set; }
    /// <summary>Can't be used right now.</summary>
    public Colour ButtonDisabledColour { get; set; }
    public Colour ButtonDisabledTextColour { get; set; }

    public PerTeam<Colour> TeamColours { get; set; } = null!;
    /// <summary>A darker shade for goalkeepers.</summary>
    public PerTeam<Colour> KeeperColours { get; set; } = null!;
    public Colour PlayerNumberColour { get; set; }
    public Colour FacingColour { get; set; }
    public Colour BallColour { get; set; }
    /// <summary>The "left" and "right" goals, tinted for the team defending them.</summary>
    public OrderedDictionary<string, Colour> GoalColours { get; set; } = null!;
    /// <summary>Slightly darker grass for each goalkeeper's box.</summary>
    public Colour BoxColour { get; set; }

    public Colour SelectedColour { get; set; }
    public Colour MoveTargetColour { get; set; }
    /// <summary>Tiles the selected player can step to.</summary>
    public Colour StepTargetColour { get; set; }
    /// <summary>Border on tiles a hovered action could reach.</summary>
    public Colour PreviewTargetColour { get; set; }
    /// <summary>Hovered move: the tiles the player's route crosses.</summary>
    public Colour RouteColour { get; set; }
    /// <summary>Hovered pass: the tiles a ground pass crosses.</summary>
    public Colour BallRouteColour { get; set; }
    /// <summary>Hovered move: opponents who'd tackle or could intercept.</summary>
    public Colour ThreatColour { get; set; }
    /// <summary>Hovered lofted ball: tiles it could land on if it misses.</summary>
    public Colour MissColour { get; set; }
    /// <summary>Campaign Team screen: tiles past your half (with alpha).</summary>
    public Colour OutOfHalfShade { get; set; }

    /// <summary>The pill behind each action tag.</summary>
    public OrderedDictionary<string, Colour> TagColours { get; set; } = null!;
    public Colour TagTextColour { get; set; }

    // --- Dark mode ---

    public bool DarkMode { get; set; }
    /// <summary>Colours (by their names in the file) to use instead of the normal ones
    /// while dark mode is on.</summary>
    public OrderedDictionary<string, Colour> DarkModeColours { get; set; } = null!;
}

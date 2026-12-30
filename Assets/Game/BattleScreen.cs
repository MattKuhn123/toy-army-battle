using System;
using System.Collections.Generic;
using System.Linq;
using ToyArmy.Rules;
using UnityEngine;
using UnityEngine.UIElements;

namespace ToyArmy.Game
{
    public enum Command { Start, Restart, ChangeFormation, Rest, DigIn, Charge, Undo, Next, EndTurn }

    /// <summary>
    /// The panels, buttons and labels over the map, and the mouse and keyboard.
    /// The layout is in Assets/UI/BattleScreen.uxml and the colors and sizes in BattleScreen.uss; both open in Unity's UI Builder.
    /// </summary>
    [RequireComponent(typeof(UIDocument))]
    public sealed class BattleScreen : MonoBehaviour
    {
        const float DragStartsAfter = 6; // pixels, so a shaky click is still a click

        public event Action<Vector2> Tapped;
        public event Action<Vector2> Hovered;
        public event Action<Vector2> Dragged;
        public event Action<float, Vector2> Zoomed;
        public event Action<Command> Pressed;

        VisualElement root, map, tags, pops;
        readonly Dictionary<Command, Button> buttons = new Dictionary<Command, Button>();
        readonly Dictionary<Unit, Label> tagOf = new Dictionary<Unit, Label>();
        readonly Dictionary<Unit, int> menShown = new Dictionary<Unit, int>();
        readonly List<(Label Label, Vector3 At, float Born)> popping = new List<(Label, Vector3, float)>();
        Dictionary<Unit, UnitPiece> pieces;
        Battle battle;
        MapCamera view;
        Vector2? pressedAt;
        Vector2 lastAt;
        bool dragging;
        float bannerUntil;

        static readonly Dictionary<KeyCode, Command> Keys = new Dictionary<KeyCode, Command>
        {
            [KeyCode.F] = Command.ChangeFormation, [KeyCode.R] = Command.Rest, [KeyCode.D] = Command.DigIn, [KeyCode.C] = Command.Charge,
            [KeyCode.U] = Command.Undo, [KeyCode.N] = Command.Next, [KeyCode.Return] = Command.EndTurn, [KeyCode.KeypadEnter] = Command.EndTurn
        };

        void OnEnable()
        {
            root = GetComponent<UIDocument>().rootVisualElement;
            map = root.Q("map");
            tags = root.Q("tags");
            pops = root.Q("pops");
            foreach (Command c in Enum.GetValues(typeof(Command)))
            {
                string id = char.ToLowerInvariant(c.ToString()[0]) + c.ToString().Substring(1) + "Button";
                var button = root.Q<Button>(id);
                button.focusable = false; // keys always go to the game
                button.clicked += () => Pressed?.Invoke(c);
                buttons[c] = button;
            }
            map.RegisterCallback<PointerDownEvent>(Down);
            map.RegisterCallback<PointerMoveEvent>(Moved);
            map.RegisterCallback<PointerUpEvent>(Up);
            map.RegisterCallback<PointerLeaveEvent>(_ => Show("forecast", false));
            map.RegisterCallback<WheelEvent>(e => Zoomed?.Invoke(e.delta.y > 0 ? 1.12f : 1 / 1.12f, ToScreen(e.mousePosition)));
            map.focusable = true;
            map.RegisterCallback<KeyDownEvent>(Key);
            // Clicking a button or panel takes the keys away from the map, so take them back.
            map.RegisterCallback<BlurEvent>(_ => map.schedule.Execute(() => map.Focus()));
            map.Focus();
            Show("problems", false);
            Show("ending", false);
            Show("banner", false);
            Show("forecast", false);
        }

        // ---- Mouse, touch and keys

        /// <summary>From the panel's own units, counted down from the top, to screen pixels, counted up from the bottom.</summary>
        Vector2 ToScreen(Vector2 p)
        {
            Rect all = root.panel.visualTree.layout;
            return new Vector2(p.x / all.width * Screen.width, (1 - p.y / all.height) * Screen.height);
        }

        void Down(PointerDownEvent e)
        {
            map.Focus();
            pressedAt = lastAt = ToScreen(e.position);
            dragging = false;
            map.CapturePointer(e.pointerId);
        }

        void Moved(PointerMoveEvent e)
        {
            Vector2 at = ToScreen(e.position);
            if (pressedAt is Vector2 from)
            {
                if (!dragging && (at - from).magnitude > DragStartsAfter) dragging = true;
                if (dragging) Dragged?.Invoke(at - lastAt);
                lastAt = at;
            }
            else Hovered?.Invoke(at);
            var forecast = root.Q("forecast");
            forecast.style.left = e.position.x + 18;
            forecast.style.top = e.position.y + 18;
        }

        void Up(PointerUpEvent e)
        {
            map.ReleasePointer(e.pointerId);
            bool tap = pressedAt != null && !dragging;
            pressedAt = null;
            if (tap && e.button == 0) Tapped?.Invoke(ToScreen(e.position));
        }

        void Key(KeyDownEvent e)
        {
            Vector2 center = new Vector2(Screen.width, Screen.height) / 2;
            float step = Screen.height * 0.08f;
            if (Keys.TryGetValue(e.keyCode, out Command c))
                Pressed?.Invoke(c == Command.EndTurn && IsShown("title") ? Command.Start : c);
            else if (e.keyCode == KeyCode.LeftArrow) Dragged?.Invoke(new Vector2(step, 0));
            else if (e.keyCode == KeyCode.RightArrow) Dragged?.Invoke(new Vector2(-step, 0));
            else if (e.keyCode == KeyCode.UpArrow) Dragged?.Invoke(new Vector2(0, -step));
            else if (e.keyCode == KeyCode.DownArrow) Dragged?.Invoke(new Vector2(0, step));
            else if (e.character == '+' || e.character == '=') Zoomed?.Invoke(1 / 1.12f, center);
            else if (e.character == '-') Zoomed?.Invoke(1.12f, center);
            else return;
            e.StopPropagation();
        }

        // ---- What is shown

        public void Begin(Battle b, Dictionary<Unit, UnitPiece> unitPieces, MapCamera camera)
        {
            battle = b; pieces = unitPieces; view = camera;
            foreach (Unit u in battle.Units)
            {
                var tag = new Label { pickingMode = PickingMode.Ignore };
                tag.AddToClassList("tag");
                tag.AddToClassList(u.Side == Side.Green ? "green" : "tan");
                tags.Add(tag);
                tagOf[u] = tag;
                menShown[u] = u.Men;
            }
        }

        void Show(string element, bool shown) => root.Q(element).EnableInClassList("hidden", !shown);
        bool IsShown(string element) => !root.Q(element).ClassListContains("hidden");
        void Write(string label, string text) => root.Q<Label>(label).text = text;

        public void ShowProblems(IEnumerable<string> problems)
        {
            Show("title", false);
            Show("problems", true);
            Write("problemList", string.Join("\n", problems));
        }

        public void Refresh(Unit unit, bool charging, bool busy)
        {
            Write("turn", $"Turn {battle.Turn} of {battle.LastTurn}");
            Write("side", battle.Over ? "Battle over" : $"{battle.Active} to move");
            Label side = root.Q<Label>("side");
            side.EnableInClassList("green", battle.Active == Side.Green);
            side.EnableInClassList("tan", battle.Active == Side.Tan);
            Write("greenScore", $"Green {battle.Score(Side.Green).Total}");
            Write("tanScore", $"Tan {battle.Score(Side.Tan).Total}");
            Write("flags", string.Join("   ", battle.Flags.Select(f => $"{f.Name}: {(f.Owner == null ? "nobody" : f.Owner.ToString())}, {f.Value}")));

            Show("unitPanel", unit != null && !unit.Gone);
            bool orders = unit != null && !busy && battle.MayOrder(unit);
            if (unit != null) Describe(unit);
            Enable(Command.ChangeFormation, orders && battle.CanChangeFormation(unit));
            Enable(Command.Rest, orders && battle.CanRest(unit));
            Enable(Command.DigIn, orders && battle.CanDigIn(unit));
            Enable(Command.Charge, orders && battle.Units.Any(e => battle.CanAttack(unit, e, true)));
            Enable(Command.Undo, !busy && battle.CanUndo);
            Enable(Command.Next, !busy && !battle.Over);
            Enable(Command.EndTurn, !busy && !battle.Over);
            buttons[Command.Charge].EnableInClassList("on", charging);
            if (busy) return;
            foreach (Unit u in battle.Units) menShown[u] = u.Men;
        }

        void Enable(Command c, bool on) => buttons[c].SetEnabled(on);

        void Describe(Unit u)
        {
            Write("unitName", u.Type.Name);
            Label name = root.Q<Label>("unitName");
            name.EnableInClassList("green", u.Side == Side.Green);
            name.EnableInClassList("tan", u.Side == Side.Tan);
            string state = u.Formation.Name + (u.DugIn ? ", dug in" : "") + (u.Routed ? ", routed" : "");
            Write("unitState", char.ToUpperInvariant(state[0]) + state.Substring(1));
            string guns = u.Type.Guns > 0 ? $" ({Battle.GunsLeft(u)} guns)" : "";
            Write("unitMen", $"{u.Men} of {u.Type.Men} men{guns}");
            Write("unitPoints", $"{u.Points} of {u.Type.PointsPerTurn} points");
            Write("unitRounds", $"{u.Rounds} of {u.Type.Rounds} rounds");
            Bar("health", u.Health);
            Bar("organization", u.Organization);
            Bar("morale", u.Morale);
            buttons[Command.ChangeFormation].text = NextFormation(u);
            Write("hint", Hint(u));
        }

        string NextFormation(Unit u)
        {
            if (u.Type.Formations.Length < 2) return "One formation only";
            string next = u.Type.Formations[(u.FormationIndex + 1) % u.Type.Formations.Length].Name;
            return $"Change to {next} (F) - {battle.ChangeCost(u)} points";
        }

        string Hint(Unit u)
        {
            if (battle.Over) return "";
            if (u.Side != battle.Active) return $"It is {battle.Active}'s turn.";
            if (u.Routed) return "Routed: it runs to its Commander and takes no orders until it rallies.";
            BattleNumbers n = battle.Numbers;
            if (u.Rounds == 0) return "Out of rounds: rest to get more.";
            if (u.Type.IsCommander) return $"Helps units within {n.CommanderFar} hexes. Can't attack.";
            if (u.Morale < n.MoraleToAttack) return $"Morale is too low to attack: it needs {n.MoraleToAttack}.";
            if (u.Type.Guns > 0 && !u.Formation.CanAttack) return "Deploy the guns to fire.";
            if (u.Points == 0) return "Done for this turn.";
            return "Click a pale hex to move, or a red ring to attack.";
        }

        void Bar(string name, int value)
        {
            Write(name + "Value", value.ToString());
            VisualElement fill = root.Q(name + "Fill");
            fill.style.width = Length.Percent(value);
            fill.EnableInClassList("low", value < battle.Numbers.RetreatBelowMorale);
        }

        public void ShowForecast(AttackForecast f, Unit target, bool charging)
        {
            Show("forecast", f != null);
            if (f == null) return;
            string how = f.Rear ? "Rear attack. " : f.Surprised ? "Surprise. " : "";
            Write("forecastText", $"{(charging ? "Charge" : "Attack")} {target.Type.Name}\n{how}They lose about {f.Dealt}, you lose about {f.Taken}.");
        }

        public void ShowTurn(Side side)
        {
            Show("title", false);
            Label banner = root.Q<Label>("banner");
            banner.text = $"{side}'s turn";
            banner.EnableInClassList("green", side == Side.Green);
            banner.EnableInClassList("tan", side == Side.Tan);
            Show("banner", true);
            bannerUntil = Time.time + 1.4f;
            map.Focus();
        }

        public void ShowEnd(Battle b)
        {
            (Result result, Side? winner) = b.Outcome();
            Write("endingTitle", winner == null ? "A draw" : $"{winner} wins{(result == Result.MajorWin ? " a major victory" : "")}");
            string Line(Side s) => $"{s}: {b.Score(s).Total} points. {b.Score(s).Flags} from flags, {b.Score(s).Fighting} from fighting, " +
                $"{b.Units.Where(u => u.Side == s).Sum(u => u.Type.Men - u.Men)} men lost.";
            Write("endingScores", Line(Side.Green) + "\n" + Line(Side.Tan));
            Show("ending", true);
        }

        /// <summary>A word or number that rises from a unit and fades.</summary>
        public void Pop(Unit u, string text)
        {
            var label = new Label(text) { pickingMode = PickingMode.Ignore };
            label.AddToClassList("pop");
            pops.Add(label);
            popping.Add((label, pieces[u].transform.position + new Vector3(0, 3.5f, 0), Time.time));
        }

        /// <summary>Keeps the label under a unit in step with the fight while it is being shown.</summary>
        public void SetMen(Unit u, int men) => menShown[u] = men;

        void LateUpdate()
        {
            if (battle == null) return;
            if (bannerUntil > 0 && Time.time > bannerUntil) { Show("banner", false); bannerUntil = 0; }
            foreach (var t in tagOf)
            {
                UnitPiece piece = pieces[t.Key];
                bool shown = piece.gameObject.activeSelf;
                t.Value.EnableInClassList("hidden", !shown);
                if (!shown) continue;
                t.Value.text = menShown[t.Key] + (t.Key.Routed ? " routed" : t.Key.DugIn ? " dug in" : "");
                t.Value.EnableInClassList("spent", t.Key.Side == battle.Active && t.Key.Points == 0);
                Vector3 middle = piece.Group.Middle;
                Put(t.Value, middle + new Vector3(0, -2.6f, 0));
            }
            for (int i = popping.Count - 1; i >= 0; i--)
            {
                (Label label, Vector3 at, float born) = popping[i];
                float age = Time.time - born;
                if (age > 1.3f) { label.RemoveFromHierarchy(); popping.RemoveAt(i); continue; }
                Put(label, at + new Vector3(0, age * 2, 0));
                label.style.opacity = Mathf.Clamp01((1.3f - age) * 2.5f);
            }
        }

        void Put(VisualElement e, Vector3 world)
        {
            Vector2 p = RuntimePanelUtils.CameraTransformWorldToPanel(root.panel, world, view.View);
            e.style.left = p.x;
            e.style.top = p.y;
        }
    }
}

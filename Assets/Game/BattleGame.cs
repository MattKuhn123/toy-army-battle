using System.Collections;
using System.Collections.Generic;
using System.Linq;
using ToyArmy.Rules;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace ToyArmy.Game
{
    /// <summary>Runs a battle for two people at one computer: takes their orders, and shows what the rules say happened.</summary>
    public sealed class BattleGame : MonoBehaviour
    {
        [Tooltip("The combat numbers and terrain. Double-click to open them.")]
        public BattleNumbersAsset Numbers;
        [Tooltip("The battle ends after this many turns.")]
        public int Turns = 12;
        public Board Board;
        public MapCamera Camera;
        public BattleScreen Screen;

        Dictionary<Unit, UnitPiece> pieces;
        Dictionary<Flag, FlagPiece> flags;
        Transform ground;
        Unit selected;
        bool charging;
        bool started;
        bool busy;

        public Battle Battle { get; private set; }
        public Unit Selected => selected;

        void Start()
        {
            UnitView.Pace = 1;
            BattleSetup setup = BattleSetup.Read(gameObject.scene, (uint)System.DateTime.Now.Ticks);
            if (setup.Battle == null)
            {
                foreach (string p in setup.Problems) Debug.LogError(p);
                Screen.ShowProblems(setup.Problems);
                return;
            }
            Battle = setup.Battle;
            pieces = setup.Units;
            flags = setup.Flags;
            ground = new GameObject("Fallen").transform;
            ground.SetParent(transform, false);
            foreach (var p in pieces)
            {
                p.Value.transform.position = HexLayout.Center(Battle.Map, p.Key.Position);
                p.Value.Group.Show(p.Key.Type, p.Key.Side, p.Key.FormationIndex, p.Key.Men, p.Key.Facing);
            }
            foreach (var f in flags) f.Value.Show(f.Key.Owner);

            Camera.Begin(Battle.Map);
            Camera.LookAt(Middle(Side.Green), true);
            Screen.Begin(Battle, pieces, Camera);
            Screen.Tapped += Tap;
            Screen.Hovered += Hover;
            Screen.Dragged += Camera.Drag;
            Screen.Zoomed += Camera.Zoom;
            Screen.Pressed += Press;
            Refresh();
        }

        Vector3 Middle(Side side)
        {
            List<Vector3> spots = Battle.Standing(side).Select(u => HexLayout.Center(Battle.Map, u.Position)).ToList();
            return spots.Count == 0 ? Camera.transform.position : spots.Aggregate((a, b) => a + b) / spots.Count;
        }

        // ---- Orders

        void Press(Command command)
        {
            if (command == Command.Restart) { SceneManager.LoadScene(gameObject.scene.buildIndex); return; }
            if (command == Command.Start) { started = true; Screen.ShowTurn(Battle.Active); Refresh(); return; }
            if (!started) return;
            if (busy) { UnitView.Pace = 12; return; }
            if (Battle.Over) return;
            switch (command)
            {
                case Command.ChangeFormation: if (Can(Battle.CanChangeFormation)) { Battle.ChangeFormation(selected); Restand(selected); } break;
                case Command.Rest: if (Can(Battle.CanRest)) { Battle.Rest(selected); Screen.Pop(selected, "Resting"); } break;
                case Command.DigIn: if (Can(Battle.CanDigIn)) { Battle.DigIn(selected); Screen.Pop(selected, "Dug in"); } break;
                case Command.Charge: charging = !charging && selected != null && Battle.Units.Any(e => Battle.CanAttack(selected, e, true)); break;
                case Command.Undo: if (Battle.CanUndo) { Unit u = Battle.Undo(); Restand(u); Select(u); } break;
                case Command.Next: Next(); break;
                case Command.EndTurn: StartCoroutine(EndTurn()); return;
            }
            Refresh();
        }

        bool Can(System.Func<Unit, bool> order) => selected != null && order(selected);

        void Restand(Unit u)
        {
            pieces[u].transform.position = HexLayout.Center(Battle.Map, u.Position);
            pieces[u].Group.Show(u.FormationIndex, u.Men, u.Facing);
        }

        /// <summary>Goes round the units that can still do something.</summary>
        void Next()
        {
            List<Unit> able = Battle.Standing(Battle.Active).Where(u => Battle.MayOrder(u) && u.Points > 0).ToList();
            if (able.Count == 0) return;
            Select(able[(able.IndexOf(selected) + 1) % able.Count]);
            Camera.LookAt(HexLayout.Center(Battle.Map, selected.Position));
        }

        void Select(Unit u)
        {
            selected = u;
            charging = false;
        }

        Hex? HexAt(Vector2 screenPoint) => HexLayout.At(Battle.Map, Camera.WorldAt(screenPoint));

        void Tap(Vector2 screenPoint)
        {
            if (!started) return;
            if (busy) { UnitView.Pace = 12; return; }
            Hex? at = HexAt(screenPoint);
            Unit there = at is Hex h ? Battle.UnitAt(h) : null;
            if (selected != null && !Battle.Over && at is Hex hex)
            {
                if (there != null && Battle.CanAttack(selected, there, charging)) { StartCoroutine(Attack(selected, there, charging)); return; }
                if (there == null && Battle.MayOrder(selected) && Battle.Reachable(selected).ContainsKey(hex)) { StartCoroutine(Move(selected, hex)); return; }
            }
            Select(there);
            Refresh();
        }

        void Hover(Vector2 screenPoint)
        {
            Unit there = started && !busy && HexAt(screenPoint) is Hex h ? Battle.UnitAt(h) : null;
            bool target = there != null && selected != null && Battle.CanAttack(selected, there, charging);
            Screen.ShowForecast(target ? Battle.Forecast(selected, there, charging) : null, there, charging);
        }

        // ---- Showing what happened

        IEnumerator Move(Unit u, Hex to)
        {
            Begin();
            Hex from = u.Position;
            MovePath path = Battle.Move(u, to);
            yield return Walk(u, from, path.Hexes);
            Done();
        }

        IEnumerator Attack(Unit attacker, Unit target, bool charge)
        {
            Begin();
            Screen.ShowForecast(null, null, false);
            yield return Show(Battle.Attack(attacker, target, charge));
            if (attacker.Gone || attacker.Routed) Select(null); else Select(attacker);
            Done();
        }

        IEnumerator EndTurn()
        {
            Begin();
            Select(null);
            Board.Mark(null, Enumerable.Empty<Hex>(), Enumerable.Empty<Hex>());
            List<BattleEvent> events = Battle.EndTurn();
            // Flags change hands before the next side's turn starts.
            yield return Show(events.Where(e => e.Kind == EventKind.FlagTaken));
            if (!Battle.Over)
            {
                Screen.ShowTurn(Battle.Active);
                Refresh(); // the top bar changes sides together with the banner
                Camera.LookAt(Middle(Battle.Active));
                yield return Wait(0.6f);
            }
            yield return Show(events.Where(e => e.Kind != EventKind.FlagTaken));
            Done();
        }

        void Begin()
        {
            busy = true;
            UnitView.Pace = 1;
            Refresh();
        }

        void Done()
        {
            busy = false;
            UnitView.Pace = 1;
            foreach (var p in pieces)
                if (!p.Key.Gone) Restand(p.Key); // whatever was shown, end up where the rules say
            Refresh();
            if (Battle.Over) Screen.ShowEnd(Battle);
        }

        void Refresh()
        {
            bool mine = selected != null && Battle.MayOrder(selected) && !busy;
            IEnumerable<Hex> none = Enumerable.Empty<Hex>();
            Board.Mark(selected?.Position, mine && !charging ? Battle.Reachable(selected).Keys : none,
                mine ? Battle.Units.Where(e => Battle.CanAttack(selected, e, charging)).Select(e => e.Position) : none);
            Screen.Refresh(selected, charging, busy || !started);
        }

        IEnumerator Show(IEnumerable<BattleEvent> events)
        {
            foreach (BattleEvent e in events)
            {
                UnitGroup group = e.Unit != null ? pieces[e.Unit].Group : null;
                if (group != null && !Camera.Sees(group.transform.position)) { Camera.LookAt(group.transform.position); yield return Wait(0.4f); }
                switch (e.Kind)
                {
                    case EventKind.FormationChanged:
                        group.Show(e.Formation, group.Men, group.Facing);
                        yield return Wait(0.25f);
                        break;
                    case EventKind.Volley:
                    case EventKind.HandToHand:
                        yield return Volley(e, group);
                        break;
                    case EventKind.Retreated:
                    case EventKind.Routed:
                        Screen.Pop(e.Unit, e.Kind == EventKind.Routed ? "Routed!" : "Falls back");
                        group.Show(e.Formation, e.MenLeft, group.Facing);
                        yield return Walk(e.Unit, e.From, e.Path);
                        break;
                    case EventKind.Advanced:
                        yield return Walk(e.Unit, e.From, e.Path);
                        break;
                    case EventKind.Destroyed:
                    case EventKind.Surrendered:
                        Screen.Pop(e.Unit, e.Kind == EventKind.Destroyed ? "Destroyed!" : "Surrenders!");
                        yield return Until(done => group.Perish(ground, done));
                        yield return Leave(e.Unit);
                        break;
                    case EventKind.LeftMap:
                        Screen.Pop(e.Unit, "Leaves the battle");
                        yield return Leave(e.Unit);
                        break;
                    case EventKind.Rallied:
                        Screen.Pop(e.Unit, "Rallied");
                        yield return Wait(0.5f);
                        break;
                    case EventKind.FlagTaken:
                        flags[e.Flag].Show(e.Unit.Side);
                        Screen.Pop(e.Unit, $"{e.Flag.Name} taken");
                        yield return Wait(0.6f);
                        break;
                }
            }
        }

        IEnumerator Volley(BattleEvent e, UnitGroup hit)
        {
            UnitGroup shooter = pieces[e.Shooter].Group;
            Hex from = HexUnder(shooter), to = HexUnder(hit);
            bool fired = false, fell = false;
            shooter.Fire(from.DirectionTo(to), () => fired = true);
            yield return Wait(0.15f);
            Screen.Pop(e.Unit, e.Kind == EventKind.HandToHand ? $"-{e.Losses} hand to hand" : $"-{e.Losses}");
            Screen.SetMen(e.Unit, e.MenLeft);
            hit.Lose(e.MenLeft, ground, () => fell = true);
            while (!fired || !fell) yield return null;
            yield return Wait(0.2f);
        }

        Hex HexUnder(UnitGroup group) => HexLayout.At(Battle.Map, group.transform.position).Value;

        IEnumerator Leave(Unit u)
        {
            pieces[u].gameObject.SetActive(false);
            yield return Wait(0.4f);
        }

        IEnumerator Walk(Unit u, Hex from, IReadOnlyList<Hex> path) => Until(done => pieces[u].Group.Walk(Battle.Map, from, path, done));

        static IEnumerator Until(System.Action<System.Action> act)
        {
            bool done = false;
            act(() => done = true);
            while (!done) yield return null;
        }

        /// <summary>Waits less when the player skips ahead.</summary>
        static IEnumerator Wait(float seconds)
        {
            for (float t = 0; t < seconds; t += Time.deltaTime * UnitView.Pace) yield return null;
        }
    }
}

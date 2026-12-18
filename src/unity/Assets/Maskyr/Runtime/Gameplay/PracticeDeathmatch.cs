using System.Collections.Generic;
using Maskyr.Crowd;
using Maskyr.Rules;
using UnityEngine;
using UnityEngine.InputSystem;

namespace Maskyr.Gameplay
{
    // Offline practice only. This component must never submit real XP or match results.
    public sealed class PracticeDeathmatch : MonoBehaviour
    {
        [SerializeField] private LocalInput player;
        [SerializeField] private CrowdDirector crowd;
        [SerializeField, Min(10)] private int durationSeconds = 480;
        [SerializeField] private int seed = 193;
        private const float Range = 2f, Facing = 0.5f;
        private readonly Dictionary<int, PracticeActor> actors = new();
        private readonly List<StrikeCandidate> observations = new();
        private readonly Vector3[] spawns = {
            new(0,1,-5), new(-6,1,-4), new(6,1,-4), new(0,1,7),
            new(-8,1,0), new(8,1,0), new(0,1,-9), new(0,1,10)
        };
        private MatchSession session;
        private double start;
        public bool Running => session != null && !session.Finished;
        public bool Ready => session != null;
        public int Score => Ready ? session.ScoreOf(1) : 0;
        public int Target => Ready ? session.TargetOf(1) : 0;
        public long RemainingMs => Ready ? session.RemainingMs : 0;
        public bool Alive => Ready && actors[1].Visible && session.IsAlive(1);
        public string Feedback { get; private set; } = "match-find";
        public string Result { get; private set; } = "";
        public void Configure(LocalInput localPlayer, CrowdDirector pedestrians)
        {
            player = localPlayer; crowd = pedestrians;
        }

        private void Start()
        {
            if (!player || !crowd) { enabled = false; return; }
            var local = player.GetComponent<PracticeActor>();
            if (!local) local = player.gameObject.AddComponent<PracticeActor>();
            local.Initialize(1);
            PlaceholderAvatar.SetAppearance(local.gameObject, 0);
            actors.Add(1, local);
            for (int id = 2; id <= 4; id++)
            {
                var bot = new GameObject("Practice rival");
                bot.transform.SetParent(transform, true);
                bot.transform.position = spawns[id-1];
                var cc = bot.AddComponent<CharacterController>();
                cc.height = 2; cc.radius = 0.4f;
                bot.AddComponent<PlayerMotor>();
                PlaceholderAvatar.AddTo(bot);
                PlaceholderAvatar.SetAppearance(bot, id-1);
                var actor = bot.AddComponent<PracticeActor>();
                actor.Initialize(id);
                actors.Add(id, actor);
            }
            session = new MatchSession(new DeathmatchRules(), new[] {1,2,3,4}, durationSeconds * 1000L, seed);
            start = Time.timeAsDouble;
        }

        private void Update()
        {
            if (!Ready || session.Finished) return;
            session.AdvanceTo((long)((Time.timeAsDouble - start) * 1000));
            if (session.Finished)
            {
                var winners = session.Winners();
                Result = winners.Length > 1 && System.Array.IndexOf(winners, 1) >= 0 ? "match-draw" :
                    System.Array.IndexOf(winners, 1) >= 0 ? "match-win" : "match-loss";
                player.enabled = false;
                var abilities = player.GetComponent<PracticeAbilities>();
                if (abilities) abilities.enabled = false;
                return;
            }

            foreach (var actor in actors.Values)
                if (!actor.Visible && session.IsAlive(actor.Id)) TryRespawn(actor);

            if (Alive && ((Keyboard.current != null && Keyboard.current.eKey.wasPressedThisFrame) ||
                (Gamepad.current != null && Gamepad.current.buttonWest.wasPressedThisFrame)))
                StrikeFrom(actors[1]);

            for (int id = 2; id <= 4; id++)
            {
                var actor = actors[id];
                if (!actor.Visible || !session.IsAlive(id)) continue;
                var victim = actors[session.TargetOf(id)];
                if (!victim.Visible) continue;
                var delta = Vector3.ProjectOnPlane(victim.transform.position - actor.transform.position, Vector3.up);
                var motor = actor.GetComponent<PlayerMotor>();
                var input = delta.magnitude > 1.5f ? new Vector2(delta.x,delta.z).normalized * 0.52f : Vector2.zero;
                motor.Step(input, Vector3.forward, Time.deltaTime);
                if (delta.sqrMagnitude > 0.0001f && input == Vector2.zero)
                    actor.transform.rotation = Quaternion.RotateTowards(actor.transform.rotation,
                        Quaternion.LookRotation(delta), 360 * Time.deltaTime);
                var candidate = StrikeGeometry.Observe(actor.transform,victim.transform,victim.Id);
                if (StrikeSelection.Choose(new[] { candidate }, Range, Facing).HasValue)
                    Resolve(actor, victim.Id);
            }
        }

        private void StrikeFrom(PracticeActor actor)
        {
            observations.Clear();
            foreach (var rival in actors.Values)
                if (rival != actor && rival.Visible && session.IsAlive(rival.Id))
                    observations.Add(StrikeGeometry.Observe(actor.transform,rival.transform,rival.Id));
            for (int i=0;i<crowd.Count;i++)
            {
                var civilian = crowd.AgentAt(i);
                if (civilian)
                    observations.Add(StrikeGeometry.Observe(actor.transform,civilian.transform,-i-1));
            }
            var selected = StrikeSelection.Choose(observations, Range, Facing);
            if (!selected.HasValue) { Feedback = "match-miss"; return; }
            Resolve(actor, selected.Value < 0 ? 0 : selected.Value);
        }

        private void Resolve(PracticeActor actor, int victim)
        {
            bool blended = BlendRules.IsBlended(crowd.CountNearby(actor.transform.position,2.8f,1),
                actor.GetComponent<PlayerMotor>().PlanarSpeed,2,2);
            var result = session.Strike(actor.Id,victim,true,blended);
            if (actor.Id == 1)
            {
                switch (result)
                {
                    case StrikeResult.Hit: Feedback = "match-hit"; break;
                    case StrikeResult.WrongTarget: Feedback = "match-wrong"; break;
                    case StrikeResult.Civilian: Feedback = "match-civilian"; break;
                    default: Feedback = "match-rejected"; break;
                }
            }
            if (result == StrikeResult.Hit)
            {
                actors[victim].SetHidden();
                if (victim == 1) Feedback = "match-eliminated";
            }
        }

        private void TryRespawn(PracticeActor actor)
        {
            // If all candidate points are occupied, remain hidden until a safe point clears.
            foreach (var point in spawns)
            {
                if (Physics.CheckCapsule(point + Vector3.down * 0.55f,
                    point + Vector3.up * 0.55f,0.42f,Physics.DefaultRaycastLayers,QueryTriggerInteraction.Ignore))
                    continue;
                actor.Respawn(point);
                Physics.SyncTransforms();
                if (actor.Id == 1) Feedback = "match-find";
                return;
            }
        }
    }
}

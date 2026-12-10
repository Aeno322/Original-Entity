using UnityEngine;

namespace Bodycam.Gameplay
{
    /// <summary>Base class for independent AI states.</summary>
    public abstract class AIStateBase
    {
        protected readonly AIController Controller;

        protected AIStateBase(AIController controller)
        {
            Controller = controller;
        }

        public abstract AIStateId Id { get; }
        public abstract string DisplayName { get; }

        public virtual void Enter() { }
        public virtual void Tick() { }
        public virtual void Exit() { }
    }

    public sealed class AIIdleState : AIStateBase
    {
        private float _enterTime;
        public AIIdleState(AIController controller) : base(controller) { }
        public override AIStateId Id => AIStateId.Idle;
        public override string DisplayName => "Inactivo";

        public override void Enter()
        {
            _enterTime = Time.time;
            Controller.Stop();
        }

        public override void Tick()
        {
            if (Time.time - _enterTime >= Controller.IdleDuration)
                Controller.BeginPatrol();
        }
    }

    public sealed class AIPatrolState : AIStateBase
    {
        private int _index;
        private float _waitUntil;

        public AIPatrolState(AIController controller) : base(controller) { }
        public override AIStateId Id => AIStateId.Patrol;
        public override string DisplayName => "Patrullando";

        public override void Enter()
        {
            Controller.SetSpeed(Controller.Profile != null ? Controller.Profile.PatrolSpeed : 1.4f);
            GoToCurrentPoint();
        }

        public override void Tick()
        {
            if (Controller.PatrolPoints.Count == 0)
            {
                if (Controller.ReachedDestination() && Time.time >= _waitUntil)
                {
                    _waitUntil = Time.time + Controller.PatrolWait;
                    if (Controller.TryGetRandomPointNear(Controller.transform.position, 18f, out Vector3 point))
                        Controller.MoveTo(point);
                }
                return;
            }

            if (Time.time < _waitUntil)
                return;

            if (Controller.ReachedDestination())
            {
                _waitUntil = Time.time + Controller.PatrolWait;
                _index = (_index + 1) % Controller.PatrolPoints.Count;
                GoToCurrentPoint();
            }
        }

        private void GoToCurrentPoint()
        {
            if (Controller.PatrolPoints.Count == 0)
                return;
            Transform point = Controller.PatrolPoints[_index % Controller.PatrolPoints.Count];
            if (point != null)
                Controller.MoveTo(point.position);
        }
    }

    public sealed class AIInvestigateState : AIStateBase
    {
        private float _enterTime;
        private float _nextLook;

        public AIInvestigateState(AIController controller) : base(controller) { }
        public override AIStateId Id => AIStateId.Investigate;
        public override string DisplayName => "Investigando";

        public override void Enter()
        {
            _enterTime = Time.time;
            Controller.SetSpeed(Controller.Profile != null ? Controller.Profile.InvestigateSpeed : 2f);
            if (Controller.HasMemory)
                Controller.MoveTo(Controller.LastKnownPosition);
            Controller.TryOpenNearbyDoor();
        }

        public override void Tick()
        {
            if (Controller.PlayerVisible)
            {
                Controller.BeginChase();
                return;
            }

            if (Controller.ReachedDestination() || Time.time - _enterTime > Controller.InvestigateDuration)
            {
                if (Time.time >= _nextLook)
                {
                    _nextLook = Time.time + 1.5f;
                    Vector3 random = Controller.transform.position + Controller.transform.forward * 2f;
                    Controller.FaceTowards(random);
                }

                if (Time.time - _enterTime > Controller.InvestigateDuration)
                    Controller.BeginSearch();
            }
        }
    }

    public sealed class AIObserveState : AIStateBase
    {
        private float _enterTime;
        public AIObserveState(AIController controller) : base(controller) { }
        public override AIStateId Id => AIStateId.Observe;
        public override string DisplayName => "Observando";

        public override void Enter()
        {
            _enterTime = Time.time;
            Controller.Stop();
        }

        public override void Tick()
        {
            Vector3 last = Controller.LastKnownPosition;
            Controller.FaceTowards(last);
            if (!Controller.PlayerVisible)
            {
                Controller.BeginLoseTarget();
                return;
            }
            if (Time.time - _enterTime > 0.8f)
                Controller.BeginChase();
        }
    }

    public sealed class AIChaseState : AIStateBase
    {
        private float _nextRepath;

        public AIChaseState(AIController controller) : base(controller) { }
        public override AIStateId Id => AIStateId.Chase;
        public override string DisplayName => "Persiguiendo";

        public override void Enter()
        {
            Controller.SetSpeed(Controller.Profile != null ? Controller.Profile.ChaseSpeed : 3.6f);
        }

        public override void Tick()
        {
            if (Controller.PlayerVisible)
            {
                if (Time.time >= _nextRepath)
                {
                    _nextRepath = Time.time + 0.15f;
                    Controller.MoveTo(Controller.LastKnownPosition);
                }

                float distance = Vector3.Distance(Controller.transform.position, Controller.LastKnownPosition);
                if (distance <= Controller.AttackRange)
                    Controller.BeginAttack();
                return;
            }

            if (!Controller.HasMemory)
            {
                Controller.BeginLoseTarget();
                return;
            }

            if (Time.time >= _nextRepath)
            {
                _nextRepath = Time.time + 0.3f;
                Controller.MoveTo(Controller.LastKnownPosition);
            }

            if (Controller.ReachedDestination())
                Controller.BeginSearch();
        }
    }

    public sealed class AILoseTargetState : AIStateBase
    {
        private float _enterTime;
        public AILoseTargetState(AIController controller) : base(controller) { }
        public override AIStateId Id => AIStateId.LoseTarget;
        public override string DisplayName => "Perdiendo objetivo";

        public override void Enter()
        {
            _enterTime = Time.time;
            Controller.Stop();
            Controller.ResetAlert();
        }

        public override void Tick()
        {
            if (Controller.PlayerVisible)
            {
                Controller.BeginChase();
                return;
            }
            if (Time.time - _enterTime > 1.2f)
                Controller.BeginSearch();
        }
    }

    public sealed class AISearchState : AIStateBase
    {
        private float _enterTime;
        private float _nextPoint;
        private float _nextSpotCheck;

        public AISearchState(AIController controller) : base(controller) { }
        public override AIStateId Id => AIStateId.Search;
        public override string DisplayName => "Buscando";

        public override void Enter()
        {
            _enterTime = Time.time;
            Controller.SetSpeed(Controller.Profile != null ? Controller.Profile.InvestigateSpeed : 2f);
            PickPoint();
        }

        public override void Tick()
        {
            if (Controller.PlayerVisible)
            {
                Controller.BeginChase();
                return;
            }

            if (Time.time - _enterTime > Controller.SearchDuration)
            {
                Controller.BeginReturn();
                return;
            }

            if (Time.time >= _nextPoint || Controller.ReachedDestination())
                PickPoint();

            if (Time.time >= _nextSpotCheck)
            {
                _nextSpotCheck = Time.time + 1.5f;
                Controller.SearchHidingSpots();
                Controller.TryOpenNearbyDoor();
            }
        }

        private void PickPoint()
        {
            _nextPoint = Time.time + 2.5f;
            Vector3 center = Controller.HasMemory ? Controller.LastKnownPosition : Controller.transform.position;
            if (Controller.TryGetRandomPointNear(center, 5f, out Vector3 point))
                Controller.MoveTo(point);
        }
    }

    public sealed class AIAttackState : AIStateBase
    {
        private float _enterTime;
        public AIAttackState(AIController controller) : base(controller) { }
        public override AIStateId Id => AIStateId.Attack;
        public override string DisplayName => "Atacando";

        public override void Enter()
        {
            _enterTime = Time.time;
            Controller.Stop();
        }

        public override void Tick()
        {
            Controller.FaceTowards(Controller.LastKnownPosition);
            if (!Controller.PlayerVisible)
            {
                Controller.BeginLoseTarget();
                return;
            }
            if (Time.time - _enterTime > 2f)
                Controller.BeginChase();
        }
    }

    public sealed class AIReturnState : AIStateBase
    {
        public AIReturnState(AIController controller) : base(controller) { }
        public override AIStateId Id => AIStateId.Return;
        public override string DisplayName => "Regresando";

        public override void Enter()
        {
            Controller.SetSpeed(Controller.Profile != null ? Controller.Profile.PatrolSpeed : 1.4f);
            Controller.ResetAlert();
            Controller.MoveTo(Controller.GuardPosition);
        }

        public override void Tick()
        {
            if (Controller.PlayerVisible)
            {
                Controller.BeginChase();
                return;
            }

            if (Controller.ReachedDestination())
            {
                if (Controller.PatrolPoints.Count > 0)
                    Controller.BeginPatrol();
                else
                    Controller.BeginIdle();
            }
        }
    }
}

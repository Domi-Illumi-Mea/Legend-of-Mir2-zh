using Server.MirDatabase;
using S = ServerPackets;

namespace Server.MirObjects.Monsters
{
    //anchored combat monster: never walks (plant-type sprites have no walking frames), otherwise standard melee behavior
    public class NoMoveMonster : MonsterObject
    {
        protected override bool CanMove { get { return false; } }

        protected internal NoMoveMonster(MonsterInfo info)
            : base(info)
        {
        }

        protected override bool InAttackRange()
        {
            if (Target == null || Target.CurrentMap != CurrentMap) return false;
            return Functions.InRange(CurrentLocation, Target.CurrentLocation, 1);
        }

        protected override void Attack()
        {
            if (Target == null || !Target.IsAttackTarget(this))
            {
                Target = null;
                return;
            }

            if (!CanAttack) return;

            ShockTime = 0;
            ActionTime = Envir.Time + 300;
            AttackTime = Envir.Time + AttackSpeed;
            Direction = Functions.DirectionFromPoint(CurrentLocation, Target.CurrentLocation);

            Broadcast(new S.ObjectAttack { ObjectID = ObjectID, Direction = Direction, Location = CurrentLocation, Type = 0 });

            int damage = GetAttackPower(Stats[Stat.MinDC], Stats[Stat.MaxDC]);
            if (damage == 0) return;

            DelayedAction action = new DelayedAction(DelayedType.Damage, Envir.Time + 300, Target, damage, DefenceType.AC, false);
            ActionList.Add(action);
        }

        protected override void ProcessTarget()
        {
            if (Target == null || !CanAttack) return;

            if (InAttackRange())
            {
                Attack();
                return;
            }

            if (Envir.Time < ShockTime)
            {
                Target = null;
                return;
            }
        }
    }
}

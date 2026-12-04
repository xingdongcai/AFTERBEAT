using System;

namespace MidnightMusicRoom
{
    /// <summary>Health and fixed damage for the water-court duel.</summary>
    public sealed class WuxiaCombatRules
    {
        public int MaxHealth => 10;
        public int Health { get; private set; }
        public bool Won { get; private set; }
        public bool Dead => Health <= 0;

        public WuxiaCombatRules() => Reset();

        public int ResolveAttack(bool heavy, bool hit, bool finisher)
        {
            if (!hit || Won || Dead) return 0;
            return heavy ? 3 : finisher ? 2 : 1;
        }

        public void Hurt(int damage)
        {
            if (damage < 0) throw new ArgumentOutOfRangeException(nameof(damage));
            if (Won || Dead || damage == 0) return;
            Health = Math.Max(0, Health - damage);
        }

        public void MarkWon()
        {
            if (!Dead) Won = true;
        }

        public void Reset()
        {
            Health = MaxHealth;
            Won = false;
        }
    }
}

using System.Collections.Generic;

namespace XingXian.Core
{
    // ============ 战斗帧状态快照：支持实时步进战斗、怒气条、护盾条、可捕捉野生标记与特效事件 ============

    public class UnitFrame
    {
        public int UnitId;
        public int Team;
        public SavedSpirit SpiritRef;
        public float X, Y, Hp, MaxHp, Shield, Rage;
        public bool Dead;
        public bool Attacking;
        public bool Casting;
        public bool IsBoss;
        public bool IsCapturable;
        public bool IsCaptured;
        public bool CaptureDazed; // 濒死2.5秒眩晕易抓窗口！
        public bool IsClone;
        public float StunTimer;
        public float SlowTimer;
        public float SilenceTimer;
        public bool Burning;
    }

    public class BattleFrame
    {
        public int Tick;
        public List<UnitFrame> Units = new List<UnitFrame>();
        public List<string> Events = new List<string>();
    }
}

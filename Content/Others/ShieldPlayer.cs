using Microsoft.Xna.Framework;
using System;
using Terraria;
using Terraria.ModLoader;

namespace OurMod.Content.Others
{
    public class ShieldPlayer : ModPlayer
    {
        // 护盾当前值
        public int CurrentShield { get; private set; }

        // 护盾值上限（超出上限的部分不再累加）
        public const int MaxShield = 300;

        // 衰减计时器（60帧 = 1秒）
        private int _decayTimer;
        private const int DecayIntervalTicks = 720; // 12秒

        // 护盾承伤后的无敌帧时长（帧）
        private const int ShieldIFrames = 40; // 0.67秒，可调，不受十字项链加成

        // 标记：本帧是否已由护盾不足分支处理过，避免重复扣盾
        private bool _shieldPenetrationHandled;

        public void AddShield(int amount)
        {
            if (amount <= 0) return;
            CurrentShield = Math.Min(MaxShield, CurrentShield + amount);    // 受上限限制
            // 故意不重置 _decayTimer
        }

        public override void ResetEffects()
        {
            if (CurrentShield <= 0)
            {
                CurrentShield = 0;
            }
            // 每帧重置穿透标记
            _shieldPenetrationHandled = false;
        }

        public override void PostUpdateEquips()
        {
            if (CurrentShield > 0)
            {
                _decayTimer++;
                if (_decayTimer >= DecayIntervalTicks)
                {
                    _decayTimer = 0;
                    int loss = (int)Math.Floor(CurrentShield * 0.05f + 4);
                    CurrentShield = Math.Max(0, CurrentShield - loss);
                }
            }
            else
            {
                _decayTimer = 0;
            }
        }

        public override void ModifyHurt(ref Player.HurtModifiers modifiers)
        {
            if (CurrentShield <= 0) return;
            if (Player.immune) return; // 无敌期间不处理护盾

            // 护盾不足时的穿透处理必须在这里完成：
            // 因为 FreeDodge 返回 false 后伤害会继续结算，
            // 而 HurtInfo 是 struct，在 FreeDodge 里改 info.Damage 无效。
            //
            // 注意：此时无法直接读取“经过防御减伤后的最终伤害”，
            // 但可以在 ModifyHurtInfo 回调中拿到最终 HurtInfo 后再判断。
            modifiers.ModifyHurtInfo += OnModifyHurtInfo;
        }

        private void OnModifyHurtInfo(ref Player.HurtInfo info)
        {
            if (CurrentShield <= 0) return;
            if (_shieldPenetrationHandled) return;
            if (Player.immune) return;

            int incomingDamage = info.Damage; // 此时已是最终伤害

            if (CurrentShield >= incomingDamage)
            {
                // 护盾足够：标记由 FreeDodge 处理，这里不改伤害
                return;
            }

            // 护盾不足：清空护盾，把最终伤害削减为穿透后的剩余值
            int remainingDamage = incomingDamage - CurrentShield;
            CurrentShield = 0;
            info.Damage = Math.Max(1, remainingDamage); // 原版至少造成1点伤害[citation:2]
            _shieldPenetrationHandled = true;

            // 赋予无敌帧，阻止下一帧接触伤害立刻再次触发
            Player.immune = true;
            Player.immuneTime = ShieldIFrames;
            Player.immuneNoBlink = true;
        }

        public override bool FreeDodge(Player.HurtInfo info)
        {
            if (CurrentShield <= 0) return false;
            if (Player.immune) return false; // 无敌期间不触发护盾闪避
            if (_shieldPenetrationHandled) return false; // 已由穿透分支处理

            int incomingDamage = info.Damage;

            if (CurrentShield >= incomingDamage)
            {
                // 护盾足够：完全闪避，扣盾，给无敌帧
                CurrentShield -= incomingDamage;
                Player.immune = true;
                Player.immuneTime = ShieldIFrames;
                Player.immuneNoBlink = true;
                return true;
            }

            // 护盾不足的情况已由 OnModifyHurtInfo 处理，这里返回 false
            return false;
        }
    }
}

/*
规则：
    1.护盾值：
        每次获得护盾时与剩余护盾量全部计算到一起；
        上限设为300；
        护盾值随时间流失，每12s流失(5%当前护盾量+固定4护盾量)（这样衰减既防止过多积累护盾又防止小额护盾长期存在），扣除值向下取整；
        获得新护盾时扣除计时器不重置，防止频繁获得护盾来维持高护盾量。
    2.承伤：
        每次承伤时护盾优先承受伤害，护盾值1:1抵消原本应该扣除的血量（即护盾扣除值会受防御减伤影响）；
        若伤害超过当前总护盾值则超过的部分继续结算到血量扣除。
    3.显示：
        剩余护盾值数值显示在血条旁（后面会追加护盾包裹效果）（这个功能目前实现于"Content/UI/ShildUISystem.cs"）。
    4.很可惜，护盾受击给予的无敌帧时长不受十字项链加成，固定位0.67s。
*/
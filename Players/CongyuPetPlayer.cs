using System;
using Microsoft.Xna.Framework;
using Terraria;
using Terraria.Audio;
using Terraria.DataStructures;
using Terraria.ID;
using Terraria.ModLoader;
using OurMod.Content.Buffs;
using OurMod.Content.Items.Weapons;
using OurMod.Content.Projectiles.Pets;

namespace OurMod.Players;

/// <summary>
/// 丛雨的全部玩家侧状态：跟随 / 骑头顶 / 护盾层数。
/// ModPlayer：挂在玩家身上的逻辑容器，每个玩家各有一份实例，tML 自动注册。
/// 这里用 PostUpdate：所有原版玩家逻辑（含手持物品更新）都跑完之后调用。
///
/// 为什么不走 buff 驱动：玩家身上 buff 栏位是有限的（44 格 + mod 扩展），
/// 装了东方小伙伴这类宠物 mod 后经常是满的。AddBuff 在栏位满时会「踢掉一个增益腾位置」，
/// 下一 tick 又被加回来，于是每 tick 都响一次获得 buff 的音效。
/// 所以丛雨本体完全由 ModPlayer 生成；护盾 buff 只在「还没有」的时候加一次。
/// </summary>
public class CongyuPetPlayer : ModPlayer
{
    /// <summary>护盾最多 3 层。</summary>
    public const int MaxProtectStacks = 3;

    /// <summary>每多少 tick 涨一层，600 tick = 10 秒。</summary>
    private const int StackInterval = 600;

    /// <summary>受到攻击后的无敌时间，30 tick = 0.5 秒（60 tick = 1 秒）。</summary>
    private const int ImmuneTicks = 30;

    /// <summary>跟随状态下最终伤害的倍率（0.85 = 少受 15%）。</summary>
    private const float DamageResistMultiplier = 0.85f;

    /// <summary>
    /// 丛雨是否骑在玩家头顶。由葱鱼丸的右键切换（Congyuwan.UseItem 里改它）。
    /// 这个状态属于「某个玩家」，所以放在 ModPlayer 上，宠物那边通过 GetModPlayer 读。
    /// </summary>
    public bool OnHead;

    /// <summary>当前护盾层数（0..3）。每层对应一个 CongyuProtect 弹幕。</summary>
    public int ProtectStacks;

    /// <summary>距离下一次涨层的计时器。</summary>
    private int stackTimer;

    /// <summary>
    /// 丛雨是否处于「跟随」状态：手持丛雨丸、且没有骑到头顶。
    /// 护盾、减伤、回层数只在跟随状态下生效。
    /// </summary>
    public bool IsFollowing => !OnHead && Player.HeldItem.type == ModContent.ItemType<Congyuwan>();

    public override void PostUpdate()
    {
        // 只在本地玩家身上判断（联机时其他玩家的手持状态由各自的客户端处理）
        if (Player.whoAmI != Main.myPlayer)
            return;

        // ---- 骑到头顶：这是唯一会「彻底清空」护盾的操作 ----
        if (OnHead)
        {
            ClearProtect();
            return;
        }

        // ---- 没拿丛雨丸：只收掉视觉，层数保留 ----
        // 切一下物品就把层数清零太坑，所以这里和 ClearProtect 分开：
        // 弹幕和 buff 图标消失，但 ProtectStacks 原样留着重回来。
        if (!IsFollowing)
        {
            RemoveOrbVisuals();
            return;
        }

        EnsurePetProjectile();

        // ---- 护盾回层 ----
        if (ProtectStacks < MaxProtectStacks)
        {
            stackTimer++;
            if (stackTimer >= StackInterval)
            {
                stackTimer = 0;
                ProtectStacks++;
                SyncProtectProjectiles();
            }
        }

        // 有层数就挂上 buff（只在没有的时候加，避免每 tick 触发 AddBuff 的副作用）
        if (ProtectStacks > 0)
        {
            int buffType = ModContent.BuffType<CongyuProtect>();
            if (Player.FindBuffIndex(buffType) < 0)
            {
                // 36000 tick = 10 分钟，配合 buffNoTimeDisplay 不显示倒计时，只是维持图标
                Player.AddBuff(buffType, 36000, quiet: true);
            }
        }

        // 切回丛雨丸的那一帧，把存着的层数重新变成看得见的弹幕
        SyncProtectProjectiles();
    }

    /// <summary>生成丛雨本体（如果还没有）。</summary>
    private void EnsurePetProjectile()
    {
        int petType = ModContent.ProjectileType<CongyuPet>();
        if (Player.ownedProjectileCounts[petType] > 0)
            return;

        // GetSource_ItemUse：声明「这个弹幕是使用某物品产生的」，用于伤害归因
        Projectile.NewProjectile(Player.GetSource_ItemUse(Player.HeldItem),
            Player.Center, Vector2.Zero, petType, 0, 0f, Player.whoAmI);
    }

    /// <summary>
    /// 让护盾弹幕的数量与层数一致：层数多了补、少了删。
    /// 补的时候给新弹幕写 ai[0] = 序号，决定它站在圆周上的哪个角度。
    /// </summary>
    private void SyncProtectProjectiles()
    {
        int protectType = ModContent.ProjectileType<CongyuProtectOrb>();

        int alive = 0;
        for (int i = 0; i < Main.maxProjectiles; i++)
        {
            Projectile p = Main.projectile[i];
            if (p.active && p.owner == Player.whoAmI && p.type == protectType)
                alive++;
        }

        // 不够就补
        for (int k = alive; k < ProtectStacks; k++)
        {
            int idx = Projectile.NewProjectile(Player.GetSource_ItemUse(Player.HeldItem),
                Player.Center, Vector2.Zero, protectType, 0, 0f, Player.whoAmI);

            // ai[0]：给弹幕自己读的序号，0/1/2 分别站在 0°、120°、240°
            Main.projectile[idx].ai[0] = k;
        }

        // 多了就删（从后往前删，避免索引错乱）
        int excess = alive - ProtectStacks;
        for (int i = Main.maxProjectiles - 1; i >= 0 && excess > 0; i--)
        {
            Projectile p = Main.projectile[i];
            if (!p.active || p.owner != Player.whoAmI || p.type != protectType)
                continue;
            p.Kill();
            excess--;
        }
    }

    /// <summary>
    /// 只移除「看得见」的部分：护盾弹幕 + buff 图标。
    /// ProtectStacks 原样保留，切回丛雨丸时会立刻变回对应的弹幕数量。
    /// </summary>
    private void RemoveOrbVisuals()
    {
        int buffType = ModContent.BuffType<CongyuProtect>();
        if (Player.FindBuffIndex(buffType) >= 0)
            Player.ClearBuff(buffType);

        // ownedProjectileCounts：玩家名下的弹幕计数，O(1)，用它先短路避免每 tick 扫全表
        int protectType = ModContent.ProjectileType<CongyuProtectOrb>();
        if (Player.ownedProjectileCounts[protectType] > 0)
            KillOrbs();
    }

    /// <summary>杀掉这名玩家身上所有的护盾分身。</summary>
    private void KillOrbs()
    {
        int protectType = ModContent.ProjectileType<CongyuProtectOrb>();

        for (int i = 0; i < Main.maxProjectiles; i++)
        {
            Projectile p = Main.projectile[i];
            if (p.active && p.owner == Player.whoAmI && p.type == protectType)
                p.Kill();
        }
    }

    /// <summary>
    /// 彻底清空护盾：层数归零、移除 buff、杀掉所有护盾弹幕。
    /// 由「骑到头顶」和「复活」调用。切物品走 RemoveOrbVisuals，不动层数。
    /// </summary>
    public void ClearProtect()
    {
        ProtectStacks = 0;
        stackTimer = 0;

        int buffType = ModContent.BuffType<CongyuProtect>();
        if (Player.FindBuffIndex(buffType) >= 0)
            Player.ClearBuff(buffType);

        int protectType = ModContent.ProjectileType<CongyuProtectOrb>();
        if (Player.ownedProjectileCounts[protectType] > 0)
            KillOrbs();
    }

    /// <summary>
    /// 每 tick 最开头调用（在原版把所有状态重置成 false 之后）。
    /// 原版在这里把 noKnockback 清成 false，所以 mod 想常驻免击退就得写在这里。
    /// </summary>
    public override void ResetEffects()
    {
        // 有护盾层数且丛雨在跟随时，完全免疫击退。
        // noKnockback：true = 击退无效（钴盾 / 黑曜石盾用的就是这个字段）
        if (ProtectStacks > 0 && IsFollowing)
            Player.noKnockback = true;
    }

    /// <summary>
    /// 修改受到的伤害：只要丛雨在跟随，最终伤害固定 ×0.85（少受 15%）。
    /// ModifyHurt：在扣血之前、所有伤害加成算完之后调用。
    /// 注意这里不能把伤害乘成 0——文档明确写了「玩家至少受 1 点伤害」，
    /// 真正免伤要走 ConsumableDodge。
    /// </summary>
    public override void ModifyHurt(ref Player.HurtModifiers modifiers)
    {
        if (IsFollowing)
            modifiers.FinalDamage *= DamageResistMultiplier;
    }

    /// <summary>
    /// 消耗型闪避：满足下面任一条件时碎掉一层护盾、顶掉这次伤害：
    ///   1) 最终伤害 ≥ 生命上限的 1/4
    ///   2) 最终伤害 ≥ 当前生命值（这一下会打死人）
    /// ConsumableDodge 能拿到 HurtInfo（含已经算完的最终伤害 info.Damage），
    /// 这是唯一能「按伤害大小」判断免不免的钩子——ImmuneTo 跑在最前面，拿不到伤害数值。
    /// 返回 true 后原版直接 return 0，不掉血、不触发 OnHurt。
    /// </summary>
    public override bool ConsumableDodge(Player.HurtInfo info)
    {
        if (ProtectStacks <= 0 || !IsFollowing)
            return false;

        // statLifeMax2 是算上装备/药水/buff 之后的有效上限；statLife 是当前血量
        bool tooBig = info.Damage >= Player.statLifeMax2 / 4;
        bool lethal = info.Damage >= Player.statLife;

        if (!tooBig && !lethal)
            return false;

        BreakOneLayer();
        return true;
    }

    /// <summary>
    /// 碎掉一层护盾：层数 -1、给 0.2 秒无敌帧、放水晶碎裂声、
    /// 以被消耗那一层的弹幕位置为中心炸一圈绿色发光粒子。
    /// </summary>
    private void BreakOneLayer()
    {
        Vector2 center = Player.Center;

        // 先抓住一个现存分身的位置，再把它杀掉，用它的位置做特效中心
        int protectType = ModContent.ProjectileType<CongyuProtectOrb>();
        for (int i = 0; i < Main.maxProjectiles; i++)
        {
            Projectile p = Main.projectile[i];
            if (!p.active || p.owner != Player.whoAmI || p.type != protectType)
                continue;

            center = p.Center;
            p.Kill();
            break;
        }

        ProtectStacks--;
        stackTimer = 0;

        // 无敌：immune 只对「普通伤害」（cooldownCounter = -1）有效，
        // 岩浆、方块接触这类持续伤害走的是 hurtCooldowns[]，必须两个都设，否则下一 tick 立刻又打进来。
        // hurtCooldowns 是 int[5]（Player.cs:3556），索引对应：
        //   0 = 方块接触（岩浆块 TouchDamageImmediate）
        //   1 = 鞭子
        //   2 = Boss
        //   3 = 神庙
        //   4 = 岩浆浸泡（lavaWet）
        Player.immune = true;
        Player.immuneTime = ImmuneTicks;
        for (int i = 0; i < Player.hurtCooldowns.Length; i++)
            Player.hurtCooldowns[i] = ImmuneTicks;

        // 混乱之脑同款闪避残影：这个计数器 > 0 时，原版绘制会自动在玩家周围
        // 转一圈画出 6 个玩家自己的幻影（只在 300→270 这 30 tick 内可见，约 0.5 秒）。
        // 幻影颜色跟随玩家装备，改不成绿色，所以下面再补一圈绿色粒子做「绿影」。
        Player.brainOfConfusionDodgeAnimationCounter = 300;

        // 水晶碎裂声：SoundID.Item27 = 原版水晶方块被敲碎时的音效
        SoundEngine.PlaySound(SoundID.Item27 with { Volume = 0.85f, PitchVariance = 0.12f }, center);

        // 绿色粒子：从这一层的位置溅开。
        // GreenFairy 自带发光；scale 每 tick 变小 → 体积和亮度一起衰减，最后淡出消失。
        for (int i = 0; i < 12; i++)
        {
            Dust dust = Dust.NewDustPerfect(center, DustID.GreenFairy,
                Main.rand.NextVector2Circular(4.5f, 4.5f), Alpha: 20,
                newColor: Color.LimeGreen, Scale: Main.rand.NextFloat(1.0f, 1.5f));
            dust.noGravity = true;
            dust.fadeIn = 0.3f;   // fadeIn：原版用它做「逐渐显现再消失」的透明度曲线
        }

        // 再补一圈环绕玩家的绿色光点，和上面那 6 个原版幻影叠在一起，看着就是「绿色重影」
        for (int i = 0; i < 6; i++)
        {
            float angle = MathHelper.TwoPi * i / 6f;
            Vector2 pos = Player.Center + new Vector2(0f, 28f) + new Vector2(0f, 42f).RotatedBy(angle);
            Dust dust = Dust.NewDustPerfect(pos, DustID.GreenFairy,
                (pos - Player.Center) * 0.02f, Alpha: 90,
                newColor: Color.LimeGreen, Scale: 1.5f);
            dust.noGravity = true;
            dust.fadeIn = 0.5f;
        }

        SyncProtectProjectiles();
    }

    /// <summary>
    /// 复活时清掉「骑在头上」与护盾状态，否则重生后直接落在头顶、还带着层数。
    /// OnRespawn：玩家从死亡状态复活的那一刻，只调用一次。
    /// </summary>
    public override void OnRespawn()
    {
        OnHead = false;
        ClearProtect();
    }
}

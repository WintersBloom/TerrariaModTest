using System;
using Microsoft.Xna.Framework;
using Terraria;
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

    /// <summary>受到攻击后的无敌时间，12 tick = 0.2 秒。</summary>
    private const int ImmuneTicks = 12;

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
    /// 修改受到的伤害。跟随状态且有护盾层数时，最终伤害 ×0.85。
    /// ModifyHurt：在扣血之前、所有伤害加成算完之后调用。
    /// </summary>
    public override void ModifyHurt(ref Player.HurtModifiers modifiers)
    {
        if (ProtectStacks > 0 && IsFollowing)
            modifiers.FinalDamage *= DamageResistMultiplier;
    }

    /// <summary>
    /// 已经受伤后调用：消耗一层护盾，并给 0.2 秒无敌帧。
    /// 减益 / 环境伤害（中毒、着火、摔落、溺水）不消耗层数。
    /// </summary>
    public override void OnHurt(Player.HurtInfo info)
    {
        if (ProtectStacks <= 0 || !IsFollowing)
            return;

        // DamageSource.SourceOtherIndex：PlayerDeathReason 里记录「非生物来源」的编号。
        if (info.DamageSource != null && info.DamageSource.SourceOtherIndex >= 0)
            return;

        ProtectStacks--;

        // 无敌帧：immune = true 期间不再受伤，immuneTime 是剩余 tick 数
        Player.immune = true;
        Player.immuneTime = ImmuneTicks;

        SyncProtectProjectiles();

        // 碎掉一层的视觉反馈：绿色粒子炸开
        for (int i = 0; i < 10; i++)
        {
            Dust dust = Dust.NewDustPerfect(Player.Center, DustID.GreenFairy,
                Main.rand.NextVector2Circular(4f, 4f), Alpha: 30,
                newColor: Color.LimeGreen, Scale: Main.rand.NextFloat(0.9f, 1.3f));
            dust.noGravity = true;
        }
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

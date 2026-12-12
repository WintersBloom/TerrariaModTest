using System;
using Microsoft.Xna.Framework;
using Terraria;
using Terraria.ID;
using Terraria.ModLoader;
using OurMod.Content.Items.Weapons;
using OurMod.Players;

namespace OurMod.Content.Projectiles.Pets;

/// <summary>
/// 丛雨宠物（跟随玩家的小人）。
/// ModProjectile：弹幕/宠物/召唤物的基类，tML 自动注册并分配类型 ID。
/// 和 TouhouPets 的写法一致的地方：Main.projPet[Type] = true、跟随点用 Offset + 速度平滑、spriteDirection 按速度/玩家朝向切。
/// 不同的地方：不继承它的 BasicTouhouPet（那个基类带对话系统、跨 mod 交互、520 行，我们不需要）。
/// </summary>
public class CongyuPet : ModProjectile
{
    /// <summary>跟随点在玩家身上偏移多少格（负数 = 玩家朝右时站在左边）。</summary>
    private const float FollowOffsetX = -48f;
    private const float FollowOffsetY = -16f;

    /// <summary>离玩家超过这个距离就直接瞬移过去，防止被甩掉。</summary>
    private const float TeleportDistance = 1200f;

    /// <summary>走路帧数：贴图前 3 帧（0/1/2）是睁眼走路，后 2 帧（3/4）是闭眼。</summary>
    private const int WalkFrameCount = 3;

    /// <summary>走路每帧停留多少 tick。</summary>
    private const int WalkFrameDuration = 8;

    /// <summary>正在眨眼时还剩多少 tick；0 表示没在眨。</summary>
    private int blinkTimer;

    /// <summary>这只是在谁的客户端上。Projectile.owner 是生成者玩家下标。</summary>
    public Player Owner => Main.player[Projectile.owner];

    public override void SetStaticDefaults()
    {
        Main.projFrames[Type] = 5;    // 贴图竖排 5 帧（48×260 = 5 × 48×52）
        Main.projPet[Type] = true;    // 标记为宠物：会被 F11 隐藏宠物开关影响、也能被宠物染料染色
    }

    public override void SetDefaults()
    {
        Projectile.width = 48;        // 碰撞箱宽：等于单帧贴图宽
        Projectile.height = 52;       // 碰撞箱高：等于单帧贴图高
        Projectile.friendly = true;   // 友方弹幕（不会误伤玩家）
        Projectile.penetrate = -1;    // -1 = 无限穿透，宠物本来就不碰怪
        Projectile.tileCollide = false;  // 不撞方块，否则会卡在墙里
        Projectile.ignoreWater = true;   // 水里不减速度
        Projectile.netImportant = true;  // 联机时强制同步给其他玩家
        Projectile.timeLeft = 2;      // 每 tick 都重置，永远不过期
    }

    /// <summary>
    /// 绘制顺序的关键：护盾分身设了 hide = true，自己不画，
    /// 在这里「先画分身、再让原版画丛雨本体」，于是丛雨永远盖在分身上面。
    /// 返回 true 表示继续走原版的绘制流程。
    /// </summary>
    public override bool PreDraw(ref Color lightColor)
    {
        DrawProtectOrbs();
        return true;
    }

    /// <summary>把同一名玩家身上的所有护盾分身画一遍（画在丛雨之前 = 在下面一层）。</summary>
    private void DrawProtectOrbs()
    {
        int protectType = ModContent.ProjectileType<CongyuProtectOrb>();

        // ownedProjectileCounts：O(1) 查询，没分身就直接跳过
        if (Owner.ownedProjectileCounts[protectType] <= 0)
            return;

        var texture = Terraria.GameContent.TextureAssets.Projectile[protectType].Value;
        Vector2 origin = texture.Size() / 2f;

        for (int i = 0; i < Main.maxProjectiles; i++)
        {
            Projectile orb = Main.projectile[i];
            if (!orb.active || orb.owner != Projectile.owner || orb.type != protectType)
                continue;

            Vector2 drawPos = orb.Center - Main.screenPosition;
            Main.EntitySpriteDraw(texture, drawPos, null, Color.White, orb.rotation,
                origin, orb.scale, Microsoft.Xna.Framework.Graphics.SpriteEffects.None, 0f);
        }
    }

    public override void AI()
    {
        Player player = Owner;

        // 1) 只认「手里拿着葱鱼丸」这一个条件：拿着 → 一定活着；放下 → 立刻 Kill。
        //    生成逻辑在 CongyuPetPlayer 里，同样只看手持，所以不会出现「Kill 完又被重建」的来回闪。
        bool holding = player.HeldItem.type == ModContent.ItemType<Congyuwan>();
        if (!holding)
        {
            Projectile.Kill();
            return;
        }
        Projectile.timeLeft = 2;   // 续命，防止 2 tick 后自然消失

        // 2) 决定目标点。
        //    OnHead = true（手持葱鱼丸时按了右键）→ 骑在玩家头顶；
        //    否则 → 跟在玩家侧后方。
        Projectile.tileCollide = false;

        var petPlayer = player.GetModPlayer<CongyuPetPlayer>();   // GetModPlayer<T>()：取这个玩家身上的 ModPlayer 实例
        bool onHead = petPlayer.OnHead;

        Vector2 target;
        if (onHead)
        {
            // Player.Top：玩家碰撞箱顶部的中点。
            // 再往上抬 36 像素 = 宠物中心的位置，这样它的脚正好踩在头顶上。
            target = player.Top + new Vector2(0f, -36f);
        }
        else
        {
            // 注意：这里**不要**加 player.gfxOffY。
            // gfxOffY 是玩家走路时上下颠的那几个像素，宠物每 tick 跟着它改目标点，
            // 就会一直上下哆嗦——这就是「莫名其妙抖动」的第一来源。
            target = player.MountedCenter + new Vector2(FollowOffsetX * player.direction, FollowOffsetY);
        }

        float dist = Vector2.Distance(Projectile.Center, target);
        if (dist > TeleportDistance)
        {
            Projectile.Center = target;   // 太远直接瞬移
            Projectile.velocity = Vector2.Zero;
            dist = 0f;
        }

        // 速度不是「每 tick 直接赋值」，而是朝期望速度插值，否则在目标点两侧会一帧正一帧反地抖
        if (dist < 4f)
        {
            // 到点了：迅速刹住，别在目标点附近来回横跳
            Projectile.velocity *= 0.5f;
            if (Projectile.velocity.Length() < 0.1f)
                Projectile.velocity = Vector2.Zero;
        }
        else
        {
            // 期望速度 = 单位方向 × 大小，大小随距离增长但封顶，避免远距离瞬移感
            float speed = MathF.Min(dist * 0.12f, 14f);
            Vector2 desired = Vector2.Normalize(target - Projectile.Center) * speed;
            Projectile.velocity = Vector2.Lerp(Projectile.velocity, desired, 0.35f);   // 0.35 = 平滑系数，越小越软
        }

        // 3) 转向。贴图是「正面」的，spriteDirection 只决定要不要水平镜像。
        //    头顶模式下固定跟玩家朝向；地面模式用两个不同阈值（迟滞），
        //    避免 dist 在阈值附近来回跳时方向左右乱翻——这是抖动的第二个来源。
        if (onHead)
        {
            Projectile.spriteDirection = -player.direction;
        }
        else if (dist > 140f && Projectile.velocity.X > 0.5f)
            Projectile.spriteDirection = -1;
        else if (dist > 140f && Projectile.velocity.X < -0.5f)
            Projectile.spriteDirection = 1;
        else if (dist < 80f)
            Projectile.spriteDirection = -player.direction;

        // 4) 动画：头顶时不动，只眨眼；地面上循环前 3 帧走路
        UpdateAnimation(onHead);

        // 5) 骑在头顶时，替玩家向附近的敌怪射击
        if (onHead)
            TryShootAtEnemies(player);

        // 6) 贴图是正面站姿，不加旋转摇摆（转了会像摔倒），固定 0
        Projectile.rotation = 0f;
    }

    /// <summary>距离下一次允许射击还剩多少 tick。</summary>
    private int shootCooldown;

    /// <summary>能打到的最大距离（像素），600 = 37 格半。</summary>
    private const float ShootRange = 600f;

    /// <summary>
    /// 骑在头顶时的攻击逻辑：找到最近的敌怪就朝它射一发。
    /// 射速跟玩家当前武器的近战攻速挂钩（攻击速度加成越大，间隔越短）。
    /// </summary>
    private void TryShootAtEnemies(Player player)
    {
        if (shootCooldown > 0)
            shootCooldown--;

        // 没在冷却里就继续往下走
        if (shootCooldown > 0)
            return;

        Item weapon = player.HeldItem;
        if (weapon.IsAir)
            return;

        NPC target = FindNearestEnemy(Projectile.Center, ShootRange);
        if (target == null)
            return;

        Vector2 direction = target.Center - Projectile.Center;
        if (direction == Vector2.Zero)
            direction = Vector2.UnitX;
        direction.Normalize();

        // 伤害直接用武器当前的面板值（已含前缀、饰品、buff 加成），所以和玩家自己砍出去一致
        int damage = player.GetWeaponDamage(weapon)/4;
        float knockBack = weapon.knockBack;

        Projectile.NewProjectile(
            Projectile.GetSource_FromThis(),   // 声明「这个弹幕由本弹幕产生」，用于死亡提示/统计
            Projectile.Center,
            direction * 10f,                   // 初速度
            ModContent.ProjectileType<CongyuProjectile>(),
            damage,
            knockBack,
            player.whoAmI);

        // 冷却 = 武器基础使用间隔 ÷ 当前近战攻速倍率
        // GetAttackSpeed：返回「攻速倍率」，1 = 原速，1.5 = 快 50%（间隔变成 2/3）
        float attackSpeed = player.GetAttackSpeed(DamageClass.Melee);
        if (attackSpeed <= 0.01f)
            attackSpeed = 1f;

        shootCooldown = Math.Max(4, (int)(weapon.useTime / attackSpeed));

        // 出手时脚下冒一点绿光，提示「放出去了」
        Lighting.AddLight(Projectile.Center, 0.2f, 0.6f, 0.25f);
    }

    /// <summary>
    /// 在半径内找一个最近的、可攻击的敌怪。找不到返回 null。
    /// </summary>
    private static NPC FindNearestEnemy(Vector2 center, float maxDistance)
    {
        NPC best = null;
        float bestDistance = maxDistance;

        for (int i = 0; i < Main.maxNPCs; i++)
        {
            NPC npc = Main.npc[i];

            // active：是否在场；friendly：友好生物（城镇 NPC、宠物）；dontTakeDamage：无敌
            if (!npc.active || npc.friendly || npc.dontTakeDamage)
                continue;

            float distance = Vector2.Distance(center, npc.Center);
            if (distance > bestDistance)
                continue;

            best = npc;
            bestDistance = distance;
        }

        return best;
    }

    /// <summary>
    /// 帧动画：走路循环 0→1→2，随机概率进入眨眼，眨眼时按 3→4 播一遍再回走路。
    /// 骑在头顶时传 idle = true，就不走走路循环，只保持第 0 帧 + 眨眼。
    /// </summary>
    private void UpdateAnimation(bool idle)
    {
        if (blinkTimer > 0)
        {
            // 眨眼阶段：前 4 tick 用第 3 帧（半闭），后 4 tick 用第 4 帧（全闭）
            blinkTimer--;
            if (blinkTimer <= 0)
            {
                Projectile.frame = 0;        // 眨完眼回到第一帧，避免从闭眼帧直接跳到第 2 帧
                Projectile.frameCounter = 0;
                return;
            }
            Projectile.frame = (blinkTimer >= 4) ? 3 : 4;
            return;
        }

        if (idle)
        {
            // 骑在头上：不迈腿，固定站姿帧
            Projectile.frame = 0;
        }
        // 走路阶段：每 WalkFrameDuration tick 前进一帧，只在 0..2 之间循环
        else if (++Projectile.frameCounter >= WalkFrameDuration)
        {
            Projectile.frameCounter = 0;
            Projectile.frame = (Projectile.frame + 1) % WalkFrameCount;
        }

        // 每 tick 1/150 的概率开始眨眼：约 150/60 ≈ 2.5 秒一次
        if (Main.rand.NextBool(150))
            blinkTimer = 8;
    }
}

using Terraria;
using Terraria.ModLoader;

namespace OurMod.Content.Buffs;

/// <summary>
/// 丛雨的愤怒：身上带这个 buff 的目标，被丛雨丸打中时伤害 ×1.15。
/// 伤害倍率本身写在 Congyuwan.ModifyHitNPC 里，这里只负责「标记状态 + 显示图标」。
/// </summary>
public class CongyuAngry : ModBuff
{
    public override void SetStaticDefaults()
    {
        // Main.debuff：把图标标成减益。
        // 效果一：游戏绘制时会自动给图标叠一层红色——这就是原版减益图标的「红色通用底」来源，
        //         贴图本身其实是纯黑底 + 图案，红底不是画在图里的。
        // 效果二：加 buff 时会被排到增益后面。
        Main.debuff[Type] = true;

        // Main.buffNoSave：true 表示退出世界后不保留。减益一般都不保留。
        Main.buffNoSave[Type] = true;
    }

    // Update(Player, ref int) / Update(NPC, ref int) 故意不重写：
    // 这个 buff 本身不产生任何每 tick 效果，倍率在武器命中时算一次就够。
}

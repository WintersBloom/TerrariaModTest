using Terraria;
using Terraria.ModLoader;
using OurMod.Players;

namespace OurMod.Content.Buffs;

/// <summary>
/// 丛雨的守护：最多 3 层，每层在玩家身边飘一个丛雨分身。
/// 层数存在 CongyuPetPlayer.ProtectStacks 里，这个 buff 只用于「显示图标 + 显示层数」。
/// </summary>
public class CongyuProtect : ModBuff
{
    public override void SetStaticDefaults()
    {
        // buffNoTimeDisplay：不显示剩余秒数（层数才是真正的状态，时间只用来维持图标）
        Main.buffNoTimeDisplay[Type] = true;

        // buffNoSave：退出世界不保留
        Main.buffNoSave[Type] = true;
    }

    /// <summary>
    /// 修改 buff 的显示文本。buff 名字和描述来自本地化文件，
    /// 这里在描述后面追加当前层数，让玩家能看出还剩几层。
    /// </summary>
    public override void ModifyBuffText(ref string buffName, ref string tip, ref int rare)
    {
        var mp = Main.LocalPlayer.GetModPlayer<CongyuPetPlayer>();
        tip += $"\n护盾层数：{mp.ProtectStacks} / {CongyuPetPlayer.MaxProtectStacks}";
    }
}

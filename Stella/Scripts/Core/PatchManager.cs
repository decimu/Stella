using Stella.Scripts.Roles.Impostor;

namespace Stella.Scripts.Core;

/// <summary>
/// 本体（NoS / Among Us）の関数に Harmony で処理を後付けする場所。
/// ゲームの起動中に static コンストラクタが1回だけ呼ばれる。
/// </summary>
[NebulaPreprocess(PreprocessPhase.PostFixStructure)]
public class PatchManager
{
  static readonly Harmony harmony = new("Stella.PatchManager");

  static PatchManager()
  {
    harmony.Patch(typeof(Vent).GetMethod(nameof(Vent.CanUse)), null, new HarmonyMethod(typeof(Fuse.Ability).GetMethod("VentCanUsePostfix")));
    harmony.Patch(typeof(InvalidVent).GetMethod("SetLevel"), null, new HarmonyMethod(typeof(Fuse.Ability).GetMethod("InvalidVentPostfix")));
  }
}

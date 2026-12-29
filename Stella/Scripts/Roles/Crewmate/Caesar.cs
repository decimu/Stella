namespace Stella.Scripts.Roles.Crewmate;

/// <summary>
/// Caesar（独裁者）のロール情報を定義するクラス。
/// </summary>
public class Caesar : DefinedRoleTemplate, DefinedSingleAbilityRole<Caesar.Ability>, DefinedRole, HasCitation
{
  private Caesar() : base("caesar", new(170, 70, 150), RoleCategory.CrewmateRole, NebulaTeams.CrewmateTeam, [],
    othersAssignments: () => {
      return [new((_, _)=> (Madmate.MyRole, Madmate.GenerateArgument(Rebel.MyRole)), RoleCategory.CrewmateRole)];
    }
  )
  {}

  Citation? HasCitation.Citation => AddonCitations.JinroJudgement;

  DefinedRole[] DefinedRole.AdditionalRoles => [Rebel.MyRole];

  static private readonly IRelativeCooldownConfiguration ProclamationCooldownOption = NebulaAPI.Configurations.KillConfiguration("options.role.caesar.proclamationCooldown", CoolDownType.Ratio, (0f, 30f, 2.5f), 20f, (-20f, 20f, 2.5f), 0f, (0.125f, 1f, 0.125f), 0.5f);

  static private readonly Image proclamationButtonSprite = NebulaAPI.AddonAsset.GetResource("Impostor/Fuse/ShortOffButton.png")!.AsImage(115f)!;

  public Ability CreateAbility(GamePlayer player, int[] arguments) => new(player, arguments.GetAsBool(0), arguments.GetAsBool(1));

  static public readonly Caesar MyRole = new();

  public class Ability : AbstractPlayerUsurpableAbility, IPlayerAbility
  {
    int[] IPlayerAbility.AbilityArguments => [IsUsurped.AsInt(), Used.AsInt()];

    static readonly RemoteProcess<(GamePlayer player, float second)> RpcCaesarProclamation = new(
      "CaesarProclamation", (message, _) => {
        NebulaAPI.Logging.DefaultLogger.Message($"[Caesar] 宣言を受信 {message.player.Name} {message.second}秒");
      });

      bool Used;

    public Ability(GamePlayer player, bool isUsurped, bool used) : base(player, isUsurped)
    {
      Used = used;

      if(AmOwner)
      {
        // 独裁宣言開始のボタン
        var proclamationButton = NebulaAPI.Modules.AbilityButton(this, MyPlayer, VirtualKeyInput.Ability ,"caesar.proclamation",
          ProclamationCooldownOption.Cooldown, "proclamation", proclamationButtonSprite);
        
        proclamationButton.OnClick = (button) => {
          //ここでRpcをInvokeする。
          RpcCaesarProclamation.Invoke((MyPlayer, 1f));
        };
      }
    }
  }
}
namespace Stella.Scripts.Roles.Crewmate;

/// <summary>
/// Rebel（反逆者）のロール情報を定義するクラス。
/// 単独では出現せず、シーザーと一緒に、マッドメイトの能力として割り当てる。
/// </summary>
public class Rebel : DefinedRoleTemplate, DefinedSingleAbilityRole<Rebel.Ability>, DefinedRole, HasCitation, IAssignableDocument
{
  // 単独では出現しないので、人数と確率の設定も、設定画面の項目も作らない
  private Rebel() : base("rebel", new(255, 105, 65), RoleCategory.CrewmateRole, NebulaTeams.CrewmateTeam, [], withAssignmentOption: false, withOptionHolder: false)
  {}

  Citation? HasCitation.Citation => AddonCitations.JinroJudgement;

  Image? DefinedAssignable.IconImage => iconImage;
  static readonly Image iconImage = NebulaAPI.AddonAsset.GetResource("Crewmate/Rebel/Rebel.png")!.AsImage()!;

  // 勝利条件などはマッドメイトの説明に任せ、ここではヒントだけを出す
  bool IAssignableDocument.HasTips => true;

  public Ability CreateAbility(GamePlayer player, int[] arguments) => new(player, arguments.GetAsBool(0));

  // マッドメイトに載せられる能力であることを示す
  AbilityAssignmentStatus DefinedRole.AssignmentStatus => AbilityAssignmentStatus.CanLoadToMadmate;

  static public readonly Rebel MyRole = new();

  public class Ability : AbstractPlayerUsurpableAbility, IPlayerAbility
  {
    int[] IPlayerAbility.AbilityArguments => [IsUsurped.AsInt()];

    // 生きているだけで効く能力。独裁者を処刑させる処理は Caesar.cs にある
    public Ability(GamePlayer player, bool isUsurped) : base(player, isUsurped)
    {}
  }
}

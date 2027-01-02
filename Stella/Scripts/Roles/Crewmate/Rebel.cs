namespace Stella.Scripts.Roles.Crewmate;

/// <summary>Rebel（反逆者）。独裁者と一緒に、マッドメイトの能力として割り当てる。効果は Caesar.cs にある。</summary>
public class Rebel : DefinedRoleTemplate, DefinedSingleAbilityRole<Rebel.Ability>, DefinedRole, HasCitation, IAssignableDocument
{
  // 一覧で出る説明文は設定項目から読まれるので、設定画面には隠したまま用意する
  private Rebel() : base("rebel", new(255, 105, 65), RoleCategory.CrewmateRole, NebulaTeams.CrewmateTeam, [], withAssignmentOption: false, optionHolderPredicate: () => false)
  {}

  Citation? HasCitation.Citation => AddonCitations.JinroJudgement;

  Image? DefinedAssignable.IconImage => iconImage;
  static readonly Image iconImage = NebulaAPI.AddonAsset.GetResource("Crewmate/Rebel/Rebel.png")!.AsImage()!;

  bool IAssignableDocument.HasTips => true;

  public Ability CreateAbility(GamePlayer player, int[] arguments) => new(player, arguments.GetAsBool(0));

  AbilityAssignmentStatus DefinedRole.AssignmentStatus => AbilityAssignmentStatus.CanLoadToMadmate;

  static public readonly Rebel MyRole = new();

  public class Ability : AbstractPlayerUsurpableAbility, IPlayerAbility
  {
    int[] IPlayerAbility.AbilityArguments => [IsUsurped.AsInt()];

    public Ability(GamePlayer player, bool isUsurped) : base(player, isUsurped)
    {}
  }
}

namespace Stella.Scripts.Roles.Crewmate;

/// <summary>
/// Rebel（反逆者）のロール情報を定義するクラス。
/// 単独では出現せず、シーザーと一緒に、マッドメイトの能力として割り当てる。
/// </summary>
public class Rebel : DefinedRoleTemplate, DefinedSingleAbilityRole<Rebel.Ability>, DefinedRole, HasCitation
{
  // 単独では出現しないので、人数と確率の設定も、設定画面の項目も作らない
  private Rebel() : base("rebel", new(255, 105, 65), RoleCategory.CrewmateRole, NebulaTeams.CrewmateTeam, [], withAssignmentOption: false, withOptionHolder: false)
  {}

  Citation? HasCitation.Citation => AddonCitations.JinroJudgement;

  public Ability CreateAbility(GamePlayer player, int[] arguments) => new(player, arguments.GetAsBool(0));

  // マッドメイトに載せられる能力であることを示す
  AbilityAssignmentStatus DefinedRole.AssignmentStatus => AbilityAssignmentStatus.CanLoadToMadmate;

  static public readonly Rebel MyRole = new();

  public class Ability : AbstractPlayerUsurpableAbility, IPlayerAbility
  {
    int[] IPlayerAbility.AbilityArguments => [IsUsurped.AsInt()];

    public Ability(GamePlayer player, bool isUsurped) : base(player, isUsurped)
    {
      if(AmOwner)
      {

      }
    }
  }
}

namespace Stella.Scripts.Roles.Impostor;

/// <summary>
/// Fuse(ヒューズ)のロール情報を定義するクラス。
/// </summary>
public class Fuse : DefinedSingleAbilityRoleTemplate<Fuse.Ability>, HasCitation, DefinedRole
{
  private Fuse() : base("fuse", VColor.ImpostorColor, RoleCategory.ImpostorRole, NebulaTeams.ImpostorTeam, [ShortCoolDownOption, ShortDurationOption, PlantCoolDownOption, NumOfJackboxesOption])
  {}

  Citation? HasCitation.Citation => Citations.TheOtherRoles;

  static private readonly FloatConfiguration ShortCoolDownOption = NebulaAPI.Configurations.Configuration("options.role.fuse.shortCoolDown", (20f, 30f, 2.5f), 25f, FloatConfigurationDecorator.Second);

  static private readonly FloatConfiguration ShortDurationOption = NebulaAPI.Configurations.Configuration("options.role.fuse.shortDuration", (8f, 14f, 1f), 8f, FloatConfigurationDecorator.Second);

  static private readonly FloatConfiguration PlantCoolDownOption = NebulaAPI.Configurations.Configuration("options.role.fuse.plantCoolDown", (0f, 20f, 2.5f), 10f, FloatConfigurationDecorator.Second);

  static private readonly IntegerConfiguration NumOfJackboxesOption = NebulaAPI.Configurations.Configuration("options.role.fuse.numOfJackboxes", (3, 5), 3);

  public override Ability CreateAbility(GamePlayer player, int[] arguments) => new Ability(player, arguments.GetAsBool(0));

  AbilityAssignmentStatus DefinedRole.AssignmentStatus => AbilityAssignmentStatus.KillersSide;

  static public readonly Fuse MyRole = new();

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
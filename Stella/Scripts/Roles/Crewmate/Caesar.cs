namespace Stella.Scripts.Roles.Crewmate;

/// <summary>
/// Caesar（シーザー）のロール情報を定義するクラス。
/// </summary>
public class Caesar : DefinedRoleTemplate, DefinedSingleAbilityRole<Caesar.Ability>, DefinedRole
{
  private Caesar() : base("caesar", new(170, 70, 150), RoleCategory.CrewmateRole, NebulaTeams.CrewmateTeam, [],
    othersAssignments: () => {
      return [new((_, _)=> (Madmate.MyRole, Madmate.GenerateArgument(Rebel.MyRole)), RoleCategory.CrewmateRole)];
    }
  )
  {}

  DefinedRole[] DefinedRole.AdditionalRoles => [Rebel.MyRole];

  public Ability CreateAbility(GamePlayer player, int[] arguments) => new(player);

  static public readonly Caesar MyRole = new();

  // 統計・画像・説明はここ

  public class Ability : AbstractPlayerAbility, IPlayerAbility
  {
    // 先頭は 0 に固定。スナッチャーに渡るクールダウン変速が、ここを『壊れているか』として読むために。
    int[] IPlayerAbility.AbilityArguments => [0];

    public Ability(GamePlayer player) : base(player)
    {
      if(AmOwner)
      {
        // 本人の画面だけの処理（ボタンなど）
      }
    }
  }
}
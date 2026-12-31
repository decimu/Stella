using Nebula.Map;

namespace Stella.Scripts.Roles.Crewmate;

/// <summary>Jetpack（ジェットパック）。燃料があるあいだ、姿を消して壁の上を飛べる。</summary>
public class Jetpack : DefinedSingleAbilityRoleTemplate<Jetpack.Ability>, DefinedRole, IAssignableDocument
{
  private Jetpack() : base("jetpack", new(245, 190, 60), RoleCategory.CrewmateRole, NebulaTeams.CrewmateTeam,
    [FuelOption, RefuelOption, SpeedOption, ScreenOption, SeeThroughWallsOption, StunOption])
  {}

  static private readonly FloatConfiguration FuelOption = NebulaAPI.Configurations.Configuration("options.role.jetpack.fuel", (3f, 30f, 1f), 8f, FloatConfigurationDecorator.Second);
  static private readonly FloatConfiguration RefuelOption = NebulaAPI.Configurations.Configuration("options.role.jetpack.refuel", (5f, 90f, 5f), 30f, FloatConfigurationDecorator.Second);
  static private readonly FloatConfiguration SpeedOption = NebulaAPI.Configurations.Configuration("options.role.jetpack.speed", (0.5f, 3f, 0.125f), 1.25f, FloatConfigurationDecorator.Ratio);
  static private readonly FloatConfiguration ScreenOption = NebulaAPI.Configurations.Configuration("options.role.jetpack.screen", (1f, 2f, 0.125f), 1.25f, FloatConfigurationDecorator.Ratio);
  static private readonly BoolConfiguration SeeThroughWallsOption = NebulaAPI.Configurations.Configuration("options.role.jetpack.seeThroughWalls", true);
  static private readonly FloatConfiguration StunOption = NebulaAPI.Configurations.Configuration("options.role.jetpack.stun", (0f, 10f, 0.5f), 3f, FloatConfigurationDecorator.Second);

  static public readonly Jetpack MyRole = new();

  static private Image LoadImage(string name, float pixelsPerUnit = 100f) => NebulaAPI.AddonAsset.GetResource($"Crewmate/Jetpack/{name}.png")!.AsImage(pixelsPerUnit)!;
  static private readonly Image iconImage = LoadImage("Jetpack");
  static private readonly Image takeOffButtonSprite = LoadImage("TakeOffButton", 115f);
  static private readonly Image landButtonSprite = LoadImage("LandButton", 115f);
  // 0 は噴射なし、1〜4 は噴射のくり返し
  static private readonly MultiImage packSprite = NebulaAPI.AddonAsset.GetResource("Crewmate/Jetpack/Pack.png")!.AsMultiImage(5, 1, 112.875f)!;
  // 0 は燃料不足、1 は離陸できる
  static private readonly MultiImage gaugeIconSprite = NebulaAPI.AddonAsset.GetResource("Crewmate/Jetpack/GaugeIcon.png")!.AsMultiImage(2, 1, 160f)!;

  Image? DefinedAssignable.IconImage => iconImage;
  bool IAssignableDocument.HasTips => true;
  bool IAssignableDocument.HasAbility => true;
  IEnumerable<AssignableDocumentImage> IAssignableDocument.GetDocumentImages()
  {
    yield return new(takeOffButtonSprite, "role.jetpack.ability.takeoff");
    yield return new(landButtonSprite, "role.jetpack.ability.land");
  }

  IEnumerable<AssignableDocumentReplacement> IAssignableDocument.GetDocumentReplacements()
  {
    yield return new("%FUEL%", FuelOption.GetValue().DecimalToString("1"));
    yield return new("%STUN%", StunOption.GetValue().DecimalToString("1"));
  }

  public override Ability CreateAbility(GamePlayer player, int[] arguments) => new(player, arguments.GetAsBool(0));

  public class Ability : AbstractPlayerUsurpableAbility, IPlayerAbility
  {
    const float MinFuelToTakeOff = 2f;
    const float AttributeDuration = 10000f; // 着陸するときにタグで外す
    const float LandingRadius = 0.2f;
    const float FrameInterval = 0.09f;
    const string InvisibleTag = "stella::jetpack.invisible";
    const string SpeedTag = "stella::jetpack.speed";
    const string ScreenTag = "stella::jetpack.screen";

    int[] IPlayerAbility.AbilityArguments => [IsUsurped.AsInt()];

    // 壁の影は画面全体で消えるので、飛んでいる本人の画面でだけ効く
    bool IPlayerAbility.EyesightIgnoreWalls => IsFlying && SeeThroughWallsOption;
    bool IPlayerAbility.BlockUsingUtility => IsFlying;
    bool IPlayerAbility.CanReport => !IsFlying;

    static readonly RemoteProcess<(GamePlayer player, bool isFlying)> RpcFly = new(
      "JetpackFly", (message, _) => {
        if (message.player.TryGetAbility<Ability>(out var ability))
          ability.IsFlying = message.isFlying;
      });

    static readonly FieldInfo outsideTimerField = AccessTools.Field(typeof(PositionAdjuster), "OutsideTimer");

    public bool IsFlying { get; private set; } = false;

    float fuel = FuelOption;
    VVector2 takeOffPos;
    readonly SpriteRenderer packRenderer;
    float frameTimer = 0f;
    int frame = 0;

    public Ability(GamePlayer player, bool isUsurped) : base(player, isUsurped)
    {
      packRenderer = UnityHelper.CreateObject<SpriteRenderer>("Jetpack", player.VanillaPlayer.cosmetics.transform, VVector3.Zero, LayerExpansion.GetPlayersLayer());
      packRenderer.enabled = false;
      this.BindGameObject(packRenderer.gameObject);

      if (AmOwner)
      {
        var button = NebulaAPI.Modules.AbilityButton(this, MyPlayer, VirtualKeyInput.Ability, "jetpack.fly", 0f, "jetpack.takeoff", takeOffButtonSprite,
          _ => IsFlying ? CanLandAt(MyPlayer.TruePosition) : fuel >= MinFuelToTakeOff).SetAsUsurpableButton(this);

        button.OnClick = _ => {
          if (IsFlying) Land();
          else TakeOff();
        };
        button.OnUpdate = b => {
          b.SetLabel(IsFlying ? "jetpack.land" : "jetpack.takeoff");
          b.SetImage(IsFlying ? landButtonSprite : takeOffButtonSprite);
        };

        var gauge = new AbilityGauge(FuelOption, MinFuelToTakeOff, 45f, gaugeIconSprite.AsLoader(0), gaugeIconSprite.AsLoader(1), () => fuel, () => IsFlying).Register(this);
        GameOperatorManager.Instance?.Subscribe<GameHudUpdateEvent>(_ => gauge.SetActive(!MyPlayer.IsDead && !IsUsurped), this);
      }
    }

    void TakeOff()
    {
      takeOffPos = MyPlayer.TruePosition;
      if (MyPlayer.HoldingAnyDeadBody) MyPlayer.ReleaseDeadBody();

      using (RPCRouter.CreateSection("JetpackTakeOff"))
      {
        RpcFly.Invoke((MyPlayer, true));
        MyPlayer.GainAttribute(PlayerAttributes.Invisible, AttributeDuration, false, 100, InvisibleTag);
        MyPlayer.GainSpeedAttribute(SpeedOption, AttributeDuration, false, 100, SpeedTag);
        if (ScreenOption > 1f) MyPlayer.GainAttribute(PlayerAttributes.ScreenSize, AttributeDuration, ScreenOption, false, 100, ScreenTag);
      }
      // 幽霊と同じレイヤーは壁に当たらない（ハダルの潜行と同じ）
      MyPlayer.VanillaPlayer.gameObject.layer = LayerExpansion.GetGhostLayer();
    }

    void Land()
    {
      if (!IsFlying) return;

      using (RPCRouter.CreateSection("JetpackLand"))
      {
        RpcFly.Invoke((MyPlayer, false));
        MyPlayer.RemoveAttributeByTag(InvisibleTag);
        MyPlayer.RemoveAttributeByTag(SpeedTag);
        MyPlayer.RemoveAttributeByTag(ScreenTag);
      }
      if (!MyPlayer.IsDead) MyPlayer.VanillaPlayer.gameObject.layer = LayerExpansion.GetPlayersLayer();
    }

    // 降りられない場所にいるときは、近くの床へ移してから着陸する。移したら true
    bool LandOnFloor()
    {
      if (!IsFlying) return false;

      var pos = MyPlayer.TruePosition;
      bool isOutside = !CanLandAt(pos);
      if (isOutside)
      {
        var colliderOffset = pos - MyPlayer.Position;
        MyPlayer.VanillaPlayer.NetTransform.RpcSnapTo(FindFloor(pos) - colliderOffset);
      }
      Land();
      return isOutside;
    }

    static bool CanLandAt(VVector2 pos) => MapData.GetCurrentMapData().CheckMapArea(pos, LandingRadius);

    VVector2 FindFloor(VVector2 center)
    {
      const int Directions = 24;
      for (float distance = 0.25f; distance < 15f; distance += 0.25f)
      {
        for (int i = 0; i < Directions; i++)
        {
          float angle = Mathf.PI * 2f * i / Directions;
          var pos = center + new VVector2(Mathf.Cos(angle), Mathf.Sin(angle)) * distance;
          if (CanLandAt(pos)) return pos;
        }
      }
      return takeOffPos;
    }

    [Local]
    void OnUpdateFuel(GameUpdateEvent ev)
    {
      if (MyPlayer.IsDead || MeetingHud.Instance || ExileController.Instance) return;

      if (!IsFlying)
      {
        fuel = Mathf.Min(FuelOption, fuel + ev.DeltaTime * FuelOption / RefuelOption);
        return;
      }

      // マップの外に2秒いると本家の「位置修正」ボタンが出るので、数えさせない
      outsideTimerField.SetValue(ModSingleton<PositionAdjuster>.Instance, 0f);

      fuel = Mathf.Max(0f, fuel - ev.DeltaTime);
      if (fuel > 0f) return;

      if (LandOnFloor() && StunOption > 0f) MyPlayer.GainSpeedAttribute(0f, StunOption, false, 100);
    }

    void OnUpdatePack(GameUpdateEvent ev)
    {
      if (!packRenderer) return;
      packRenderer.enabled = IsFlying && !MyPlayer.IsDead;
      if (!packRenderer.enabled) return;

      frameTimer -= ev.DeltaTime;
      if (frameTimer < 0f)
      {
        frameTimer = FrameInterval;
        frame = (frame + 1) % 4;
        packRenderer.sprite = packSprite.GetSprite(1 + frame);
      }

      // 位置は衣装と同じ基準（中心から 0.04、0.575）に、絵の中心とのずれを足した値
      var cosmetics = MyPlayer.VanillaPlayer.cosmetics;
      packRenderer.flipX = cosmetics.FlipX;
      packRenderer.transform.localPosition = new(cosmetics.FlipX ? 0.12f : -0.12f, 0.038f, -0.0002f);
      packRenderer.sortingOrder = cosmetics.skin.layer.sortingOrder;
      packRenderer.sortingGroupOrder = cosmetics.skin.layer.sortingGroupOrder;
    }

    // 本人と幽霊には半透明、ほかの生存者には見えない、という体の見え方にそろえる
    [OnlyMyPlayer]
    void OnUpdateAlpha(PlayerAlphaUpdateEvent ev)
    {
      if (packRenderer) packRenderer.color = new(1f, 1f, 1f, ev.Alpha);
    }

    [Local]
    void OnMeetingPreStart(MeetingPreStartEvent ev) => LandOnFloor();

    // 会議の席へ移ったあとなので、位置は動かさない
    [Local]
    void OnMeetingStart(MeetingStartEvent ev) => Land();

    [Local, OnlyMyPlayer]
    void OnDead(PlayerDieEvent ev) => Land();

    void IGameOperator.OnReleased()
    {
      if (AmOwner) LandOnFloor();
    }

    public override bool Usurp()
    {
      if (AmOwner) LandOnFloor();
      return base.Usurp();
    }
  }
}

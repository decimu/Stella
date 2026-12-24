namespace Stella.Scripts.Roles.Impostor;

/// <summary>
/// Fuse(ヒューズ)のロール情報を定義するクラス。
/// </summary>
public class Fuse : DefinedSingleAbilityRoleTemplate<Fuse.Ability>, HasCitation, DefinedRole, IAssignableDocument
{
  private Fuse() : base("fuse", VColor.ImpostorColor, RoleCategory.ImpostorRole, NebulaTeams.ImpostorTeam, [ShortCoolDownOption, ShortDurationOption, PlantCoolDownOption, NumOfJackboxesOption])
  {}

  Citation? HasCitation.Citation => Citations.TheOtherRoles;
  Image? DefinedAssignable.IconImage => iconImage;
  bool IAssignableDocument.HasTips => true;
  bool IAssignableDocument.HasAbility => true;
  IEnumerable<AssignableDocumentImage> IAssignableDocument.GetDocumentImages()
  {
    yield return new(plantButtonSprite, "role.fuse.ability.plant");
    yield return new(shortButtonSprite, "role.fuse.ability.short");
  }

  IEnumerable<AssignableDocumentReplacement> IAssignableDocument.GetDocumentReplacements()
  {
    yield return new("%SEC%", ShortDurationOption.GetValue().DecimalToString("1"));
    yield return new("%NUM%", NumOfJackboxesOption.GetValue().ToString());
  }

  static readonly Image iconImage = NebulaAPI.AddonAsset.GetResource("Impostor/Fuse/Fuse.png")!.AsImage()!;

  static private readonly FloatConfiguration ShortCoolDownOption = NebulaAPI.Configurations.Configuration("options.role.fuse.shortCoolDown", (20f, 30f, 2.5f), 25f, FloatConfigurationDecorator.Second);

  static private readonly FloatConfiguration ShortDurationOption = NebulaAPI.Configurations.Configuration("options.role.fuse.shortDuration", (8f, 14f, 1f), 8f, FloatConfigurationDecorator.Second);

  static private readonly FloatConfiguration PlantCoolDownOption = NebulaAPI.Configurations.Configuration("options.role.fuse.plantCoolDown", (0f, 20f, 2.5f), 10f, FloatConfigurationDecorator.Second);

  static private readonly IntegerConfiguration NumOfJackboxesOption = NebulaAPI.Configurations.Configuration("options.role.fuse.numOfJackboxes", (3, 5), 3);

  public override Ability CreateAbility(GamePlayer player, int[] arguments) => new(player, arguments.GetAsBool(0), arguments.Get(1, NumOfJackboxesOption), arguments.GetAsBool(2), arguments.Skip(3).ToArray());

  AbilityAssignmentStatus DefinedRole.AssignmentStatus => AbilityAssignmentStatus.KillersSide;

  static public readonly Fuse MyRole = new();

  static readonly Image plantButtonSprite = NebulaAPI.AddonAsset.GetResource(string.Format("Impostor/Fuse/PlantButton.png"))!.AsImage(115f)!;

  static readonly MultiImage jackboxSprite = NebulaAPI.AddonAsset.GetResource("Impostor/Fuse/Jackbox.png")!.AsMultiImage(18,1,100f)!;

  static readonly Image shortButtonSprite = NebulaAPI.AddonAsset.GetResource(string.Format("Impostor/Fuse/ShortButton.png"))!.AsImage(115f)!;
  static readonly Image shortOffButtonSprite = NebulaAPI.AddonAsset.GetResource(string.Format("Impostor/Fuse/ShortOffButton.png"))!.AsImage(115f)!;

  [NebulaPreprocess(PreprocessPhase.PostRoles)]
  public class Jackbox : NebulaSyncStandardObject
  {
    public const string MyGlobalTag = "JackboxGlobal";
    public const string MyLocalTag = "JackboxLocal";

    public Jackbox(VVector2 pos, bool isLocal) : base(pos, ZOption.Just, true, jackboxSprite.GetSprite(0), isLocal){}

    //Jackboxの作り方をあらかじめ登録しておく（全員用と自分用の2つ）。座標は float 配列 {x, y} で渡され、VVector2 に直して使う。
    static Jackbox()
    {
      NebulaSyncObject.RegisterInstantiater(MyGlobalTag, (args) => new Jackbox(new VVector2(args[0], args[1]), false));
      NebulaSyncObject.RegisterInstantiater(MyLocalTag, (args) => new Jackbox(new VVector2(args[0], args[1]), true));
    }
  }

  public class Ability : AbstractPlayerUsurpableAbility, IPlayerAbility
  {
    private int[]? globalJackboxes = null;
    private List<NebulaSyncStandardObject> localJackboxes = null!;
    private readonly List<int> jackboxIds = [];
    private readonly List<VVector2> jackboxPositions = [];
    public int LeftPlants { get; private set; } = 0;
    int[] IPlayerAbility.AbilityArguments => [IsUsurped.AsInt(), LeftPlants, (globalJackboxes != null).AsInt(), 
      ..globalJackboxes ?? jackboxPositions.SelectMany(p => new int[] { (int)(p.x * 100), (int)(p.y * 100) })];

    static private readonly RoleRPC.Definition UpdateLeftPlants = RoleRPC.Get<Ability>("fuse.leftPlants", (ability, num, _) => {
      ability.LeftPlants = num;
      NebulaAPI.Logging.NebulaLogger("Fuse").Message($"LeftPlants sync: Player{ability.MyPlayer.PlayerId} -> {num}"); // 確認用（NebulaLog.txt に出る）。確認できたら消す
    });

    //プラント状況を全員に共有する（視覚化しない）rpc
    static readonly RemoteProcess<(GamePlayer player, float x, float y)> RpcFusePlant = new(
      "FusePlant", (message, _) => {
        if(message.player.TryGetAbility<Ability>(out Ability? ability)){
          ability.jackboxPositions.Add(new VVector2(message.x, message.y));
          NebulaAPI.Logging.NebulaLogger("Fuse").Message($"Plant sync: Player{message.player.PlayerId} ({message.x:F2}, {message.y:F2}) count={ability.jackboxPositions.Count}"); // 確認用。確認できたら消す
        }
      }
    );

    //公開したことを全員に伝えるためのrpc
    static readonly RemoteProcess<(GamePlayer player, int[] ids)> RpcFusePublish = new(
      "FusePublish", (message, _) => {
        if(message.player.TryGetAbility<Ability>(out Ability? ability)){
          ability.globalJackboxes = message.ids;
          NebulaAPI.Logging.NebulaLogger("Fuse").Message($"Publish sync: Player{message.player.PlayerId} ids=[{string.Join(", ", message.ids)}]"); // 確認用。確認できたら消す
        }
      }
    );

    public Ability(GamePlayer player, bool isUsurped, int leftPlants, bool isPublished, int[] jackboxData) : base(player, isUsurped)
    {
      LeftPlants = leftPlants;
      if(isPublished)
      {
        globalJackboxes = jackboxData;
      } else {
        for(int i=0; i + 1 < jackboxData.Length; i+= 2)
        {
          float x = jackboxData[i] / 100f;
          float y = jackboxData[i + 1] / 100f;
          jackboxPositions.Add(new VVector2(x,y));
        }
      }
      if(AmOwner)
      {
        localJackboxes = new();
        if(!isPublished)
        {
          jackboxPositions.ForEach(p => {
            var jackbox = NebulaSyncObject.LocalInstantiate(Jackbox.MyLocalTag, new float[] { p.x, p.y });
            // 試合記録に残すためのIDを記録する
            jackboxIds.Add(jackbox.ObjectId);
            // びっくり箱をグローバル化待ちリストに追加する
            localJackboxes.Add((jackbox.SyncObject as NebulaSyncStandardObject)!);

          });
        }
        GameObject? lockSprite = null;

        bool isBlackOut = false;

        float lastRemainingTime = 0f;

        float canSwitchTime = 1.5f;

        // びっくり箱設置ボタンを作る
        var plantButton = NebulaAPI.Modules.AbilityButton(this, MyPlayer, VirtualKeyInput.Ability, "fuse.plant",
          PlantCoolDownOption, "plant", plantButtonSprite,
          _ => globalJackboxes == null && LeftPlants > 0, _ => LeftPlants > 0).ShowUsesIcon(0, LeftPlants.ToString()).SetAsUsurpableButton(this);

        var shortButton = NebulaAPI.Modules.EffectButton(this, MyPlayer, VirtualKeyInput.SecondaryAbility, "fuse.short", ShortCoolDownOption, ShortDurationOption,
          "short", shortButtonSprite, _ => LeftPlants == 0, null).SetAsUsurpableButton(this);
        shortButton.Priority = 1;

        shortButton.OnEffectStart = (button) => {
          RpcFuseShort.Invoke(true);
          isBlackOut = true;
          if(lastRemainingTime != 0f)
          {
            button.EffectTimer?.Start(lastRemainingTime);
            lastRemainingTime = 0f;
          }
        };

        shortButton.OnEffectEnd = (button) => {
          var timer = button.CoolDownTimer as GameTimer;
          RpcFuseShort.Invoke(false);
          isBlackOut = false;
          if(lastRemainingTime != 0f)
          {
            timer?.SetRange(canSwitchTime); //再停電までの時間。場合によってはオプション化する
            button.CoolDownTimer?.Start(); 
          } else 
          {
            timer?.SetRange(ShortCoolDownOption);
            button.StartCoolDown();
          }
        };

        shortButton.OnUpdate = (button) => {
          button.SetLabel(isBlackOut ? "shortoff" : "short");
          button.SetImage(isBlackOut ? shortOffButtonSprite : shortButtonSprite);
        };

        shortButton.OnClick = (button) => {
          if(!button.IsInEffect)
          {
            button.StartEffect();
            return;
          }

          lastRemainingTime = button.EffectTimer!.CurrentTime;
          button.InterruptEffect();
        };

        shortButton.OnMeeting = (button) => {
          var timer = button.CoolDownTimer as GameTimer;
          lastRemainingTime = 0f;
          timer?.SetRange(ShortCoolDownOption);
          if(button.IsInEffect){
            button.InterruptEffect();
          }
        };

        // 置き切る前だけ鍵をかける。置き切った状態で能力が作り直されたとき（チェインシフターでの交換など）に、鍵が外れなくなるのを防ぐ。
        if(LeftPlants > 0) {
          lockSprite = shortButton.AddLockedOverlay();
        }

        plantButton.OnClick = (button) => {
          if(LeftPlants > 0)
          {
            PlantJackbox();
            LeftPlants--;
            UpdateLeftPlants.RpcSync(MyPlayer, LeftPlants);
            button.StartCoolDown();
            button.UpdateUsesIcon(LeftPlants.ToString());
            // 置き切ったら鍵を外し、Short のクールダウンを始める。鍵がかかっているかも念のため確かめる。
            if(lockSprite && LeftPlants == 0) {
              GameObject.Destroy(lockSprite!.gameObject);
              lockSprite = null;
              shortButton.StartCoolDown();
            }
          }
        };

        void PlantJackbox()
        {
          var pos = MyPlayer.TruePosition;
          // 現在のプレイヤーの位置にびっくり箱を設置する
          var jackbox = NebulaSyncObject.LocalInstantiate(Jackbox.MyLocalTag, new float[] { pos.x, pos.y });
          // 試合記録に残すためのIDを記録する
          jackboxIds.Add(jackbox.ObjectId);
          // びっくり箱をグローバル化待ちリストに追加する
          localJackboxes.Add((jackbox.SyncObject as NebulaSyncStandardObject)!);

          RpcFusePlant.Invoke((MyPlayer, pos.x, pos.y));
        }
      }
    }

    void ClearLocalJackboxes()
    {
      if(AmOwner && localJackboxes != null)
      {
        for(int i = 0; i < localJackboxes.Count; i++)
        {
          NebulaSyncObject.LocalDestroy(localJackboxes[i].ObjectId);
        }
        localJackboxes.Clear();
      }
    }

    [Local]
    void OnMeetingStart(MeetingStartEvent ev)
    {
      //びっくり箱を全て設置していたら全員に公開する
      if(MyPlayer.IsDead) return;
      if(globalJackboxes != null) return;
      if(localJackboxes == null) return;
      if(LeftPlants == 0)
      {
        globalJackboxes = new int[localJackboxes.Count];
        for(int i = 0; i < localJackboxes.Count; i++)
        {
          globalJackboxes[i] = NebulaSyncObject.RpcInstantiate(Jackbox.MyGlobalTag, new float[] {localJackboxes[i].Position.x, localJackboxes[i].Position.y}).ObjectId;
          NebulaSyncObject.LocalDestroy(localJackboxes[i].ObjectId);
        }
        RpcFusePublish.Invoke((MyPlayer, globalJackboxes));
        localJackboxes = null!;
      }
    }

    void IGameOperator.OnReleased()
    {
      ClearLocalJackboxes();
    }

    public override bool Usurp()
    {
      bool result = base.Usurp();
      ClearLocalJackboxes();
      return result;
    }
  }

  static SimpleLifespan? FuseShortLifespan = null;

  static int FuseShortCount = 0;

  //ターンをまたいで数値が引き継がれることへの対策
  static Game? FuseShortCountGame = null;

  //停電の状態を伝えるrpc
  static readonly RemoteProcess<bool> RpcFuseShort = new(
    "FuseShort",
    (message, _) => {
      if(FuseShortCountGame != NebulaAPI.CurrentGame)
      {
        FuseShortCountGame = NebulaAPI.CurrentGame;
        FuseShortCount = 0;
      }

      FuseShortCount += message ? 1 : -1;

      if(message && FuseShortCount == 1)
      {
        FuseShortLifespan = new();
        if(GamePlayer.LocalPlayer!.Role.IgnoreBlackout || GamePlayer.LocalPlayer!.AllAbilities.Any(a => a.IgnoreBlackout)) return;
        var map = NebulaAPI.CurrentGame?.CurrentMap;
        if(map == null) return;
        GameOperatorManager.Instance?.Subscribe<LightRangeUpdateEvent>(ev => {
          ev.LightQuickRange *= map.ShipMinLightRadius / map.ShipMaxLightRadius;
        }, FuseShortLifespan);
      }
      else if(FuseShortCount == 0)
      {
        FuseShortLifespan?.Release();
      }
    }
  );
}
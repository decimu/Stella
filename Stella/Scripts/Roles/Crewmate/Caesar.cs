namespace Stella.Scripts.Roles.Crewmate;

/// <summary>
/// Caesar（独裁者）のロール情報を定義するクラス。
/// 1試合に1回だけ、自分の1票で処刑先が決まる「独裁会議」を開ける。
/// </summary>
public class Caesar : DefinedRoleTemplate, DefinedSingleAbilityRole<Caesar.Ability>, DefinedRole, HasCitation, IAssignableDocument
{
  private Caesar() : base("caesar", new(170, 70, 150), RoleCategory.CrewmateRole, NebulaTeams.CrewmateTeam, [],
    // 反逆者の能力を載せたマッドメイトを、必ず1人いっしょに割り当てる
    othersAssignments: () => {
      return [new((_, _)=> (Madmate.MyRole, Madmate.GenerateArgument(Rebel.MyRole)), RoleCategory.CrewmateRole)];
    }
  )
  {
    ConfigurationHolder?.AddTags(ConfigurationTags.TagChaotic);
  }

  Citation? HasCitation.Citation => AddonCitations.JinroJudgement;

  Image? DefinedAssignable.IconImage => iconImage;
  static readonly Image iconImage = NebulaAPI.AddonAsset.GetResource("Crewmate/Caesar/Caesar.png")!.AsImage()!;

  bool IAssignableDocument.HasTips => true;
  bool IAssignableDocument.HasAbility => true;
  IEnumerable<AssignableDocumentImage> IAssignableDocument.GetDocumentImages()
  {
    yield return new(caesarButtonSprite, "role.caesar.ability.meeting");
  }

  DefinedRole[] DefinedRole.AdditionalRoles => [Rebel.MyRole];

  /// <summary>タスク中に独裁会議を開くボタンの画像</summary>
  static private readonly Image caesarButtonSprite = NebulaAPI.AddonAsset.GetResource("Crewmate/Caesar/CaesarButton.png")!.AsImage(115f)!;

  /// <summary>会議中に相手を選ぶボタンの画像</summary>
  static private readonly Image meetingButtonSprite = NebulaAPI.AddonAsset.GetResource("Crewmate/Caesar/CaesarMeetingButton.png")!.AsImage(230f)!;

  public Ability CreateAbility(GamePlayer player, int[] arguments) => new(player, arguments.GetAsBool(0), arguments.GetAsBool(1));

  static public readonly Caesar MyRole = new();

  public class Ability : AbstractPlayerUsurpableAbility, IPlayerAbility
  {
    int[] IPlayerAbility.AbilityArguments => [IsUsurped.AsInt(), Used.AsInt()];

    /// <summary>相手を選んでいないことを表す番号（タスク中に開いたとき）</summary>
    const byte NoTarget = byte.MaxValue;

    /// <summary>ボタンを押してから、始まった会議を独裁会議とみなす秒数</summary>
    const float MeetingRequestTimeout = 15f;

    /// <summary>会議中に発動したときの投票時間。独裁者がすぐ自動で投票するので短くてよい</summary>
    const float CaesarVotingTime = 15f;

    /// <summary>独裁会議の開始演出の秒数。自動の投票は、これが終わるまで待つ</summary>
    const float IntroDuration = 3.5f;

    static readonly RemoteProcess<(GamePlayer caller, byte targetId)> RpcCaesarMeeting = new(
      "CaesarMeeting", (message, _) => {
        if (message.caller.TryGetAbility<Ability>(out var ability))
          ability.BeginCaesarMeeting(message.targetId);
      });

    /// <summary>独裁会議を開いたか（1試合に1回）。能力が別の人に移っても引き継ぐ</summary>
    bool Used;

    /// <summary>今の会議が独裁会議か</summary>
    bool InCaesarMeeting = false;

    /// <summary>タスク中にボタンを押した時刻</summary>
    float? TaskMeetingRequestedAt = null;

    ModAbilityButton? caesarButton;

    public Ability(GamePlayer player, bool isUsurped, bool used) : base(player, isUsurped)
    {
      Used = used;

      if(AmOwner && !Used)
      {
        // 独裁会議を開くボタン
        caesarButton = NebulaAPI.Modules.AbilityButton(this, MyPlayer, VirtualKeyInput.Ability, "caesar.meeting",
          1f, "caesar", caesarButtonSprite).SetAsUsurpableButton(this);

        caesarButton.OnClick = (button) => {
          if (Used || MeetingHud.Instance)
            return;
          TaskMeetingRequestedAt = Time.realtimeSinceStartup;
          MyPlayer.RequestEmergencyMeeting(canInvokeInSabo: true, consumeEmergencyButton: false, showReporterBody: true, ignoreReporterDeath: false);
        };
      }
    }

    [Local]
    void OnMeetingStart(MeetingStartEvent ev)
    {
      if (Used)
        return;

      if (IsRequestedMeeting())
      {
        RpcCaesarMeeting.Invoke((MyPlayer, NoTarget));
        return;
      }

      // 普通の会議なら、投票欄に相手を選ぶボタンを出す
      NebulaAPI.CurrentGame?.GetModule<MeetingPlayerButtonManager>()?.RegisterMeetingAction(
        new(meetingButtonSprite, state => OnClickMeetingButton(state.MyPlayer), state => CanTarget(state.MyPlayer)));
    }

    /// <summary>始まった会議が、自分がボタンで頼んだ会議か</summary>
    bool IsRequestedMeeting()
    {
      if (TaskMeetingRequestedAt is not float requestedAt)
        return false;
      TaskMeetingRequestedAt = null;

      var meeting = NebulaAPI.CurrentGame?.CurrentMeeting;
      if (meeting == null)
        return false;

      bool isRecent = Time.realtimeSinceStartup - requestedAt < MeetingRequestTimeout;
      bool isMine = meeting.InvokedBy == MyPlayer;
      bool isEmergency = meeting.ReportedDeadBody == null;
      return isRecent && isMine && isEmergency;
    }

    /// <summary>自分が投票する前で、まだ誰も独裁会議にしていない間だけ選べる</summary>
    // 会議の開始演出中に false を返すと、NoS がこのボタンをその会議の間ずっと外してしまうので、演出中も true にする
    bool CanTarget(GamePlayer target) =>
      !Used
      && !MyPlayer.IsDead
      && !target.IsDead
      && !target.AmOwner
      && MeetingHud.Instance
      && MeetingHud.Instance.CurrentState is not (MeetingHud.MeetingStates.Voted or MeetingHud.MeetingStates.Results or MeetingHud.MeetingStates.Proceeding)
      && !MeetingHudExtension.ExileEvenIfTie;

    void OnClickMeetingButton(GamePlayer target)
    {
      if (!CanTarget(target) || !MeetingHudExtension.CanInvokeSomeAction)
        return;

      // 能力を奪われているときは、押しても不発に終わる
      if (IsUsurped)
      {
        Used = true;
        return;
      }

      RpcCaesarMeeting.Invoke((MyPlayer, target.PlayerId));
    }

    /// <summary>今の会議を独裁会議にする。全員の画面で動く</summary>
    void BeginCaesarMeeting(byte targetId)
    {
      Used = true;
      InCaesarMeeting = true;

      var meetingHud = MeetingHud.Instance;
      if (meetingHud)
        meetingHud.StartCoroutine(CoPlayIntro(meetingHud).WrapToIl2Cpp());

      if (targetId == NoTarget)
      {
        // タスク中に開いた: 議論の時間は残し、投票のルールだけ変える
        MeetingHudExtension.CanSkip = false;
        MeetingHudExtension.ExileEvenIfTie = true;
      }
      else
      {
        // 会議中に発動した: それまでの票を消して、すぐ投票に移る
        Nebula.Patches.MeetingModRpc.RpcChangeVotingStyle.LocalInvoke((0xFFFFFFF, false, CaesarVotingTime, true, false));
      }

      // 独裁者だけが投票できる
      MeetingHudExtension.UpdateCanVoteMask(1 << MyPlayer.PlayerId);

      if (!AmOwner)
        return;

      caesarButton?.Break();

      // 反逆者が生きていると、誰を選んでいても自分に投票してしまう
      bool isRebelAlive = GamePlayer.AllPlayers.Any(p => !p.IsDead && p.TryGetAbility<Rebel.Ability>(out _));
      if (isRebelAlive)
        VoteWhenVotingStarts(MyPlayer.PlayerId);
      else if (targetId != NoTarget)
        VoteWhenVotingStarts(targetId);
    }

    /// <summary>開始演出が終わり、投票が始まるのを待って、自動で投票する</summary>
    static void VoteWhenVotingStarts(byte targetId)
    {
      IEnumerator CoVote()
      {
        float introEndsAt = Time.time + IntroDuration;
        while (MeetingHud.Instance && (Time.time < introEndsAt || MeetingHud.Instance.CurrentState != MeetingHud.MeetingStates.NotVoted))
        {
          // 待っている間に、手で別の人へ投票できないようにする
          MeetingHudExtension.CanVote = false;
          yield return null;
        }

        if (MeetingHud.Instance)
        {
          MeetingHudExtension.CanVote = true;
          MeetingHud.Instance.Confirm(targetId);
        }
      }

      if (MeetingHud.Instance)
        MeetingHud.Instance.StartCoroutine(CoVote().WrapToIl2Cpp());
    }

    /// <summary>独裁会議の開始演出。黒い帯に文字を出し、画面のふちを独裁者の色で光らせる</summary>
    static IEnumerator CoPlayIntro(MeetingHud meetingHud)
    {
      NebulaAsset.PlaySE(NebulaAudioClip.Justice1);
      meetingHud.StartCoroutine(CoFlash().WrapToIl2Cpp());

      var intro = UnityHelper.CreateObject("CaesarIntro", meetingHud.transform, UnityEngine.Vector3.zero);
      var text = System.Random.Shared.NextSingle() < 0.1f ? "L'Etat, c'est moi." : "Caesar meeting begins...";
      meetingHud.StartCoroutine(MeetingHudModAnimations.CoAnimBackLine(intro, 3.5f, 1.25f, 6.9f).WrapToIl2Cpp());
      meetingHud.StartCoroutine(MeetingHudModAnimations.CoAnimIntroText(intro, text, 0.078f, 0f).WrapToIl2Cpp());

      yield return Effects.Wait(IntroDuration);
      if (intro)
        UnityEngine.Object.Destroy(intro);
      if (meetingHud)
        meetingHud.TitleText.text = Language.Translate("role.caesar.meetingTitle");
    }

    static IEnumerator CoFlash()
    {
      yield return Effects.Wait(0.15f);
      for (int i = 0; i < 2; i++)
      {
        AmongUsUtil.PlayCustomFlash(((DefinedAssignable)MyRole).Color, 0.2f, 0.2f, 0.3f, 0.6f);
        yield return Effects.Wait(1.3f);
      }
    }

    /// <summary>独裁者が投票したら、そこで投票を締め切る</summary>
    [OnlyHost]
    void OnVote(PlayerVoteCastEvent ev)
    {
      if (!InCaesarMeeting || ev.Voter != MyPlayer)
        return;

      IEnumerator CoEndVoting()
      {
        // 今の票が数えられるように、1フレーム待ってから締め切る
        yield return null;
        NebulaAPI.CurrentGame?.CurrentMeeting?.EndVotingForcibly(true);
      }
      MeetingHud.Instance.StartCoroutine(CoEndVoting().WrapToIl2Cpp());
    }

    /// <summary>独裁者以外の票が紛れ込んでも、集計では数えない</summary>
    [OnlyHost]
    void OnFixVote(PlayerFixVoteHostEvent ev)
    {
      if (InCaesarMeeting && ev.Player != MyPlayer)
        ev.DidVote = false;
    }

    /// <summary>独裁会議の間は、誰も推測できない</summary>
    void OnCanGuess(PlayerCanGuessPlayerLocalEvent ev)
    {
      if (InCaesarMeeting)
        ev.CanGuess = false;
    }

    void OnMeetingEnd(MeetingEndEvent ev) => InCaesarMeeting = false;
  }
}

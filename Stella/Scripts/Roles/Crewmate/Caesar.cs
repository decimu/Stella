namespace Stella.Scripts.Roles.Crewmate;

/// <summary>Caesar（独裁者）。1試合に1回だけ、自分の1票で処刑先が決まる「独裁会議」を開ける。</summary>
public class Caesar : DefinedRoleTemplate, DefinedSingleAbilityRole<Caesar.Ability>, DefinedRole, HasCitation, IAssignableDocument
{
  private Caesar() : base("caesar", new(170, 70, 150), RoleCategory.CrewmateRole, NebulaTeams.CrewmateTeam, [],
    // 反逆者を載せたマッドメイトを必ず1人割り当てる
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
    yield return new(meetingButtonSprite, "role.caesar.ability.vote");
  }

  DefinedRole[] DefinedRole.AdditionalRoles => [Rebel.MyRole];

  static private readonly Image caesarButtonSprite = NebulaAPI.AddonAsset.GetResource("Crewmate/Caesar/CaesarButton.png")!.AsImage(115f)!;

  static private readonly Image meetingButtonSprite = NebulaAPI.AddonAsset.GetResource("Crewmate/Caesar/CaesarMeetingButton.png")!.AsImage(230f)!;

  public Ability CreateAbility(GamePlayer player, int[] arguments) => new(player, arguments.GetAsBool(0), arguments.GetAsBool(1));

  static public readonly Caesar MyRole = new();

  public class Ability : AbstractPlayerUsurpableAbility, IPlayerAbility
  {
    int[] IPlayerAbility.AbilityArguments => [IsUsurped.AsInt(), Used.AsInt()];

    const byte NoTarget = byte.MaxValue; // タスク中に開いたとき
    const float MeetingRequestTimeout = 15f;
    const float CaesarVotingTime = 15f;
    const float IntroDuration = 3.5f;

    static readonly RemoteProcess<(GamePlayer caller, byte targetId)> RpcCaesarMeeting = new(
      "CaesarMeeting", (message, _) => {
        if (message.caller.TryGetAbility<Ability>(out var ability))
          ability.BeginCaesarMeeting(message.targetId);
      });

    bool Used;
    bool InCaesarMeeting = false;
    float? TaskMeetingRequestedAt = null;
    ModAbilityButton? caesarButton;

    public Ability(GamePlayer player, bool isUsurped, bool used) : base(player, isUsurped)
    {
      Used = used;

      if(AmOwner && !Used)
      {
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

      NebulaAPI.CurrentGame?.GetModule<MeetingPlayerButtonManager>()?.RegisterMeetingAction(
        new(meetingButtonSprite, state => OnClickMeetingButton(state.MyPlayer), state => CanTarget(state.MyPlayer)));
    }

    // 始まった会議が、自分がボタンで頼んだ会議か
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

    // 会議の開始演出中に false を返すと、NoS がその会議の間ずっとボタンを外してしまう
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

      // 能力を奪われているときは不発
      if (IsUsurped)
      {
        Used = true;
        return;
      }

      RpcCaesarMeeting.Invoke((MyPlayer, target.PlayerId));
    }

    // 全員の画面で動く
    void BeginCaesarMeeting(byte targetId)
    {
      Used = true;
      InCaesarMeeting = true;

      var meetingHud = MeetingHud.Instance;
      if (meetingHud)
        meetingHud.StartCoroutine(CoPlayIntro(meetingHud).WrapToIl2Cpp());

      if (targetId == NoTarget)
      {
        MeetingHudExtension.CanSkip = false;
        MeetingHudExtension.ExileEvenIfTie = true;
      }
      else
      {
        // それまでの票を消して、すぐ投票に移る
        Nebula.Patches.MeetingModRpc.RpcChangeVotingStyle.LocalInvoke((0xFFFFFFF, false, CaesarVotingTime, true, false));
      }

      MeetingHudExtension.UpdateCanVoteMask(1 << MyPlayer.PlayerId);

      if (!AmOwner)
        return;

      caesarButton?.Break();

      // 反逆者が生きていれば、誰を選んでも自分に投票する
      bool isRebelAlive = GamePlayer.AllPlayers.Any(p => !p.IsDead && p.TryGetAbility<Rebel.Ability>(out _));
      if (isRebelAlive)
        VoteWhenVotingStarts(MyPlayer.PlayerId);
      else if (targetId != NoTarget)
        VoteWhenVotingStarts(targetId);
    }

    static void VoteWhenVotingStarts(byte targetId)
    {
      IEnumerator CoVote()
      {
        float introEndsAt = Time.time + IntroDuration;
        while (MeetingHud.Instance && (Time.time < introEndsAt || MeetingHud.Instance.CurrentState != MeetingHud.MeetingStates.NotVoted))
        {
          // 演出中の手動投票を防ぐ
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

    [OnlyHost]
    void OnVote(PlayerVoteCastEvent ev)
    {
      if (!InCaesarMeeting || ev.Voter != MyPlayer)
        return;

      IEnumerator CoEndVoting()
      {
        // 今の票が数えられるまで1フレーム待つ
        yield return null;
        NebulaAPI.CurrentGame?.CurrentMeeting?.EndVotingForcibly(true);
      }
      MeetingHud.Instance.StartCoroutine(CoEndVoting().WrapToIl2Cpp());
    }

    [OnlyHost]
    void OnFixVote(PlayerFixVoteHostEvent ev)
    {
      if (InCaesarMeeting && ev.Player != MyPlayer)
        ev.DidVote = false;
    }

    void OnCanGuess(PlayerCanGuessPlayerLocalEvent ev)
    {
      if (InCaesarMeeting)
        ev.CanGuess = false;
    }

    void OnMeetingEnd(MeetingEndEvent ev) => InCaesarMeeting = false;
  }
}

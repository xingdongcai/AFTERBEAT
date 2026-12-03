using System;
using System.Collections.Generic;
using TMPro;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem;
using UnityEngine.Rendering;
using UnityEngine.SceneManagement;
using MidnightMusicRoom.Core;

namespace MidnightMusicRoom
{
    /// <summary>An independent free-movement rhythm combat test. The grid prototypes remain separate.</summary>
    public sealed partial class FreeRhythmCombatController : MonoBehaviour
    {
        public TMP_FontAsset font;
        public MusicTrack musicTrack;
        public CameraProfile cameraProfile;
        public bool autoStartOnLoad = true;
        public bool useClockyardEnvironment;
        public bool ReadHardwareInput = true;
        public string stageTitle = "Afterbeat · Rhythm Combat";
        [Min(.1f)] public float moveSpeed = 2.8f;
        [Min(.5f)] public float attackRange = .95f;
        [Range(30, 180)] public float attackConeDegrees = 150;
        [Min(.1f)] public float dodgeDistance = 1.45f;
        [Range(1,3)] public int encounterEnemyCount = 3;
        [Range(6,30)] public int enemyMaxHealth = 12;
        public bool useProceduralLocomotionFallback = true;
        public AnimationClip lowerBodyRunClip;
        public AnimationClip lowerBodyWalkClip;
        public RodinActionPoseProfile lightActionProfile=new RodinActionPoseProfile
        {resourcePath="Animation/RodinActions/GolfDrive",heightResourcePath="Animation/RodinActions/GolfDriveHeight",sourceStartTime=.966667f,sourceContactTime=1.2f,sourceEndTime=1.466667f};
        public RodinActionPoseProfile heavyActionProfile=new RodinActionPoseProfile
        {resourcePath="Animation/RodinActions/JumpAttack",heightResourcePath="Animation/RodinActions/JumpAttackHeight",sourceStartTime=.30f,sourceContactTime=1.666667f,sourceEndTime=2.166667f};
        public string ActionAnimationSource => fullBodyMotion!=null&&fullBodyMotion.HeavyKickWeight>fullBodyMotion.BoxingWeight&&fullBodyMotion.HeavyKickWeight>.001f?"RodinHeavyKick":fullBodyMotion!=null&&fullBodyMotion.BoxingWeight>.001f?"RodinBoxing":actionPose!=null&&actionPose.HasVisualPose?actionPose.Source:
            visualAttack!=null?"Procedural":"Pose";
        public float ActionAnimationSampleTime => fullBodyMotion!=null?(fullBodyMotion.HeavyKickWeight>fullBodyMotion.BoxingWeight?fullBodyMotion.HeavyKickSourceTime:fullBodyMotion.BoxingSourceTime):actionPose!=null?actionPose.SampleTime:0;
        public float ActionAnimationBlend => fullBodyMotion!=null?Mathf.Max(fullBodyMotion.HeavyKickWeight,fullBodyMotion.BoxingWeight):actionPose!=null?actionPose.Blend:0;
        public int ActionAnimationSamples => fullBodyMotion!=null?fullBodyMotion.BoxingSamples+fullBodyMotion.HeavyKickSamples:actionPose!=null?actionPose.Samples:0;
        public float ActionAnimationHeightOffset => actionPose!=null?actionPose.VisualHeightOffset:0;
        public int ActionAnimationBoneCount => fullBodyMotion!=null?fullBodyMotion.BoneCount:actionPose!=null?actionPose.BoneCount:0;
        public long ActionAnimationPlanId => fullBodyMotion!=null?fullBodyMotion.AttackPlanId:actionPose!=null?actionPose.PlanId:-1;
        [Min(.1f)] public float runWorldDistancePerClip=2.86f;
        [Min(.1f)] public float walkWorldDistancePerClip=1.04f;
        [Min(.02f)] public float lowerBodyBlendSeconds=.1f;
        [Min(.1f)] public float runSelectionSpeed=1.7f;
        public string LocomotionSource { get; private set; } = "None";
        public float LocomotionBlend { get; private set; }
        public int LocomotionSamples { get; private set; }
        public int Samples => LocomotionSamples;
        public int LocomotionLegCount { get; private set; }
        public float LastLocomotionDeltaDegrees { get; private set; }
        public bool RodinLocomotionAvailable => (fullBodyMotion!=null&&fullBodyMotion.IsReady)||LocomotionLegCount==8&&
            (lowerBodyRunClip!=null||lowerBodyWalkClip!=null);
        [Range(.03f,.4f)] public float mouseLookSensitivity=.12f;
        public bool MouseCaptured => mouseCaptured;
        public float CameraYaw => cameraYaw;
        public float CameraPitch => cameraPitch;
        [Range(0,.4f)] public float attackApproachDistance = .2f;
        [Range(0,.35f)] public float lightKnockbackDistance = .22f;
        [Range(.2f,1.2f)] public float heavyKnockbackDistance = .7f;

        [Min(.5f)] public float heavyAttackRange = 1.35f;
        [Min(1)] public int bossWindupBeats=2,bossRecoveryBeats=3;
        [Min(.5f)] public float bossSlamStartRange=3f,bossSlamHitRadius=2.4f;
        [Min(0)] public float bossLaunchCells=5;
        [Min(.2f)] public float bossLaunchSeconds=.8f;
        [Range(.1f,.8f)] public float bossLaunchHeight=.7f;
        public bool PlayerVisualHitstopActive=>localTime<visualHitstopUntil;
        public bool PlayerLaunchActive=>bossLaunch!=null&&bossLaunch.Active;
        public bool PlayerReceivingActive=>fullBodyMotion!=null&&fullBodyMotion.IsReceivingAt(localTime-hurtAt);
        public int BossImpactCount {get;private set;}
        public int BossPlayerLaunchCount {get;private set;}
        public BossGroundImpactPresentation BossImpactPresentation=>bossImpact;
        public PlayerBossLaunchMotion PlayerBossLaunch=>bossLaunch;
        [Min(1)] public float grooveCombatRange = 4f;
        public GrooveEnergyRules Groove { get; } = new GrooveEnergyRules();
        readonly GrooveMovementTracker grooveMovement = new GrooveMovementTracker();
        readonly HashSet<long> poweredAttackIds = new HashSet<long>();
        public bool KeyboardAttackControls => true;
        HeavyKickGroundRing heavyGroundRing;
        public int GrooveValue => Groove.Value;
        public bool GrooveFull => Groove.Full;
        public int GrooveGainCount => Groove.Gains;
        public int MovementGainCount => Groove.MovementGains;
        public int HitGrooveGainCount => Groove.HitGains;
        public int DodgeGrooveGainCount => Groove.DodgeGains;
        public int PoweredHeavyCount { get; private set; }
        public int PoweredHeavyHitCount { get; private set; }
        public int LastAttackDamage { get; private set; }
        public float LastKnockbackDistance { get; private set; }
        public bool PoweredAttackActive => visualAttack != null && poweredAttackIds.Contains(visualAttack.Id);
        // Authorization to press P and the stronger visual windup are separate contracts.
        public bool FourthBeatVisualWindup => visualAttack != null && !UsesHeavyCharge &&
            CombatPerformanceRules.FourthBeatHeavy(visualAttack.Kind == RhythmAttackKind.Heavy,
                visualAttack.OnBeat, visualAttack.ContactBeat, musicTrack.beatsPerBar);
        bool HeavyVisualAccent(RhythmAttackPlan plan) => plan != null &&
            (UsesHeavyCharge ? poweredAttackIds.Contains(plan.Id) :
                CombatPerformanceRules.FourthBeatHeavy(plan.Kind == RhythmAttackKind.Heavy,
                    plan.OnBeat, plan.ContactBeat, musicTrack.beatsPerBar));
        string grooveToast = "";
        float grooveToastUntil = -100;
        AudioSource grooveSource;
        AudioClip grooveGainSound, grooveReadySound;

        public FreeCombatRules Rules { get; private set; }
        public RhythmAttackSequencer Attacks { get; private set; }
        public RhythmAttackPlan ActiveAttack => Attacks != null ? Attacks.Active : null;
        public bool HasBufferedAttack => Attacks != null && Attacks.HasBuffered;
        public int RequestedAttackCount { get; private set; }
        public int BufferedAttackCount { get; private set; }
        public int AttackContactCount { get; private set; }
        public int LastContactBeat { get; private set; } = -1;
        public double LastContactErrorSeconds { get; private set; }
        public string LastComboPhrase { get; private set; } = "";
        public BeatClock Clock { get; private set; }
        public RearFollowCameraRig CameraRig { get; private set; }
        public Camera ActiveCamera => CameraRig != null ? CameraRig.OutputCamera : null;
        public Transform PlayerRoot { get; private set; }
        public Transform GroundAnchor { get; private set; }
        public Vector3 PlayerPosition => PlayerRoot != null ? PlayerRoot.position : Vector3.zero;
        public Vector3 PlayerFacing => facing;
        public IReadOnlyList<FreeEnemy> Enemies => enemies;
        public bool Paused { get; private set; }
        public bool HasStarted { get; private set; }
        public bool IsDodging => HasStarted && !Paused && localTime < dodgeUntil;
        public bool ExitReady => AliveEnemies == 0;
        public int AliveEnemies { get { int n = 0; foreach (var e in enemies) if (e.Health > 0) n++; return n; } }
        public int TotalEnemies => enemies.Count;
        public int RunDefeatedCount { get; private set; }
        public int LastDefeatHeal { get; private set; }
        public string SceneTitle => stageTitle;
        public string Feedback { get; private set; } = "Move freely. Strike to the music.";
        public int AttackCount { get; private set; }
        public int FinisherCount { get; private set; }
        public int DodgeCount { get; private set; }
        public int SuccessfulDodges { get; private set; }
        public int HurtCount { get; private set; }
        public int MissedAttacks { get; private set; }
        public event Action<string> GameplayEvent;

        public sealed class FreeEnemy
        {
            public Transform Root { get; internal set; }
            public int DesignId { get; internal set; }
            public int Health { get; internal set; } = 12;
            public int MaxHealth { get; internal set; } = 12;
            public bool IsAlive => Health > 0;
            public bool Telegraphing { get; internal set; }
            public int ResolveBeat { get; internal set; } = -1;
            public int PhraseStep { get; internal set; }
            public bool HeavyStrike { get; internal set; }
            public int TelegraphStartBeat { get; internal set; } = -1;
            public int ChargeInterruptions { get; internal set; }
            public bool Charging => Telegraphing && HeavyStrike && !Slam.Active;
            public bool BossRushActive => BossRushPhase != 0;
            public float BossRushTravel {get;internal set;}
            public int BossRushHitCount {get;internal set;}
            internal int BossRushPhase, RushLaunchBeat;
            internal float RushStartedAt, RushDistance, RushDistanceConsumed;
            internal double RushDashAt;
            internal bool RushHitConsumed;
            internal Vector3 RushDirection;
            internal Vector3 StrikeDirection = Vector3.forward;
            internal BossRushLanePresentation RushLane;
            public DollCrossIdleMotionDriver GuardIdle { get; internal set; }
            public PuppetTroupeMotionDriver PuppetMotion { get; internal set; }
            public float HeadHeight => PuppetMotion != null ? PuppetMotion.HeadHeight : 1.4f;
            internal PuppetStrikePresentation StrikeFX;
            internal CharacterController Body;
            internal Transform Visual, Arm;
            internal Quaternion ArmRest;
            internal Renderer[] Renderers, Pips;
            internal Color[] Colors;
            internal LineRenderer Warning;
            internal Vector3 Spawn;
            internal float HurtAt = -100, DefeatedAt = -100, SwingAt = -100;
            internal int NextAttackBeat;
            Vector3 knockbackDirection;
            float knockbackSpeed, knockbackSampleTime;
            internal bool PushPending => knockbackSampleTime < KnockbackUntil;
            internal float RecoilTravel { get; private set; }
            internal float RecoilTargetDistance { get; private set; }
            internal float RecoilBackwardWeight { get; private set; }
            internal float KnockbackUntil = -100, StaggerUntil = -100, DefeatDelay;
            internal bool HeavyReaction,UppercutReaction;
            internal bool IsBoss, PlaysDrumPhrase;
            internal float BossStartedAt=-100;
            internal readonly BossSlamTimeline Slam=new BossSlamTimeline();
            internal float HitHold, ReactionSide, LightReactionDuration=.24f, WallAt = -100;
            internal bool WallContact, WallPending;
            internal Vector3 WallPoint, WallNormal;

            internal void BeginPush(Vector3 direction, float distance, float duration, float now, bool hit)
            {
                WallContact = WallPending = false;
                knockbackDirection = direction.normalized;
                knockbackSpeed = distance / duration;
                knockbackSampleTime = now;
                KnockbackUntil = now + duration;
                RecoilTravel = 0;
                RecoilTargetDistance = hit ? distance : 0;
                RecoilBackwardWeight = Mathf.Clamp01(Vector3.Dot(-Root.forward, knockbackDirection));
            }

            internal void ResetPush()
            {
                BossRushPhase=0;BossRushTravel=0;BossRushHitCount=0;RushHitConsumed=false;
                RushLane?.Hide();PuppetMotion?.SetRushMotion(0,0);
                HitHold = ReactionSide = 0; WallAt = -100; WallContact = WallPending = false;
                KnockbackUntil = knockbackSampleTime = -100;
                RecoilTravel = RecoilTargetDistance = 0;
            }

            internal bool MovePush(float now)
            {
                if (!Body.enabled || knockbackSampleTime >= KnockbackUntil) return false;
                if (now <= knockbackSampleTime) return true;
                float sampleTime = Mathf.Min(now, KnockbackUntil);
                float elapsed = sampleTime - knockbackSampleTime;
                knockbackSampleTime = sampleTime;
                if (elapsed > 0)
                {
                    Vector3 before = Root.position;
                    CollisionFlags collisions = Body.Move((knockbackDirection * knockbackSpeed + Vector3.down * 2) * elapsed);
                    // Count actual outward travel for the feet. A wall consumes the requested motion.
                    float advance = Vector3.Dot(Root.position - before, knockbackDirection);
                    RecoilTravel = Mathf.Clamp(RecoilTravel + advance, 0, RecoilTargetDistance);
                    if (HeavyReaction && RecoilTargetDistance > 0 && !WallContact &&
                        (collisions & CollisionFlags.Sides) != 0 &&
                        Physics.Raycast(before + Body.center, knockbackDirection, out var wall,
                            Body.radius + knockbackSpeed * elapsed + .12f, Physics.DefaultRaycastLayers,
                            QueryTriggerInteraction.Ignore) && Vector3.Dot(wall.normal, knockbackDirection) < -.45f)
                    {
                        WallPoint = wall.point; WallNormal = wall.normal;
                        WallPending = WallContact = true;
                    }
                }
                return true;
            }
        }

        readonly List<FreeEnemy> enemies = new List<FreeEnemy>();
        readonly List<Material> materials = new List<Material>();
        MaterialPropertyBlock flash;
        readonly FreeCombatHudSnapshot snapshot = new FreeCombatHudSnapshot();
        Vector3 spawn => useClockyardEnvironment ? ClockyardCourtyardLayout.Spawn : new Vector3(0, 0, -1);
        readonly Vector3 exit = new Vector3(0, 0, 10.55f);
        CharacterController body;
        Transform girlVisual, hammer;
        Xiami04PoseDriver pose;
        RodinFullBodyMotionDriver fullBodyMotion;
        BossGroundImpactPresentation bossImpact;
        PlayerBossLaunchMotion bossLaunch;
        FreeDollEncounterDirector encounter;
        public FreeDollEncounterDirector Encounter => encounter;
        public RodinFullBodyMotionDriver FullBodyMotion => fullBodyMotion;
        RodinActionPoseLayer actionPose;
        FloorPulse floorPulse;
        RhythmAudio audioSystem;
        FreeCombatHud hud;
        CombatImpactPresentation impact;
        WorldContactJudgment worldJudgments;
        Transform leftFist, rightFist, kickFoot;
        readonly Queue<(FreeEnemy target, bool heavy, bool powered, bool beatHit, int step, bool killed, bool left, bool onBeat, bool perfect, bool fourth, bool counter)> contactEffects = new();
        public Vector3 LastImpactPoint { get; private set; }
        public int WallImpacts { get; private set; }
        Renderer exitPanel;
        Renderer[] girlRenderers;
        Color[] girlColors;
        LineRenderer hitRing;
        Material hpFull, hpEmpty, warningMaterial, ringMaterial;
        AudioSource accentSource;
        AudioClip finisherSound, whooshSound, heavyContactSound;
        AudioSource swingSource;
        RhythmAttackPlan visualAttack;
        Transform leftThigh, rightThigh, leftShin, rightShin;
        readonly Transform[] locomotionLegs=new Transform[8];
        readonly Quaternion[] locomotionBefore=new Quaternion[8],locomotionSampled=new Quaternion[8],
            locomotionPreviousSample=new Quaternion[8],locomotionSwitchFrom=new Quaternion[8];
        AnimationClip selectedLocomotionClip;
        bool selectedLocomotionIsRun;
        float locomotionPhase,locomotionClipSwitch=1,locomotionFrameDistance;
        Vector3 attackApproachVelocity;
        float attackApproachUntil=-100, locomotionSpeed, locomotionCycle;
        long flyingKickTravelPlan=-1;
        Vector3 flyingKickTravelFacing,flyingKickPreviousOffset;
        float flyingKickPreviousSourceTime;
        float visualHitstopUntil=-100, frozenAttackPoseAge=-100;
        bool lastInputOnBeat,mouseCaptured;
        int ignoreMouseDeltaFrames;
        float cameraYaw,cameraYawTarget,cameraPitch=18,cameraPitchTarget=18,cameraYawVelocity,cameraPitchVelocity;
        double actionClockCursor;
        Vector2 requestedMove;
        bool externalMove;
        Vector3 facing = Vector3.forward, dodgeDirection;
        float localTime, dodgeUntil = -100, invulnerableUntil = -100, nextDodgeAt;
        bool bufferedDodge;
        Vector2 bufferedDodgeDirection;
        float bufferedDodgeExpires;
        float hurtAt = -100, ringUntil = -100, finisherUntil = -100;
        float walkProgress;

        void Awake()
        {
            Application.runInBackground = true;
            flash = new MaterialPropertyBlock();
            if (musicTrack == null) musicTrack = ScriptableObject.CreateInstance<MusicTrack>();
            if (!musicTrack.Validate(out string error)) throw new InvalidOperationException(error);
            Rules = new FreeCombatRules(musicTrack.timingWindowSeconds, Math.Min(.06, musicTrack.timingWindowSeconds));
            BuildEnvironment();
            heavyGroundRing = new GameObject("HeavyKick_GroundRing").AddComponent<HeavyKickGroundRing>();
            heavyGroundRing.transform.SetParent(transform, false);
            PlayerRoot = new GameObject("FreeGirl_PhysicsRoot").transform;
            PlayerRoot.gameObject.layer = 2;
            PlayerRoot.position = spawn;
            body = AddBody(PlayerRoot.gameObject, .22f, 1.2f);
            bossLaunch=new PlayerBossLaunchMotion(body);
            girlVisual = ActorFactory.CreateGirl(PlayerRoot);
            fullBodyMotion = girlVisual.GetComponent<RodinFullBodyMotionDriver>();
            fullBodyMotion?.BindPresentationEvents(this);
            // Legacy rotation-only SampleAnimation needs a disabled Animator in Players.
            // The full-body PlayableGraph instead owns one enabled Animator.
            if(fullBodyMotion==null)
            {
                var samplingAnimator=girlVisual.GetComponent<Animator>();
                if(samplingAnimator==null)samplingAnimator=girlVisual.gameObject.AddComponent<Animator>();
                samplingAnimator.applyRootMotion=false;samplingAnimator.enabled=false;
            }
            foreach(var t in girlVisual.GetComponentsInChildren<Transform>(true))t.gameObject.layer=2;
            pose = fullBodyMotion==null?girlVisual.GetComponent<Xiami04PoseDriver>():null;
            leftThigh = FindRigBone(girlVisual,"LeftUpLeg","LeftThigh");
            rightThigh = FindRigBone(girlVisual,"RightUpLeg","RightThigh");
            leftShin = FindRigBone(girlVisual,"LeftLeg","LeftShin");
            rightShin = FindRigBone(girlVisual,"RightLeg","RightShin");
            if(lowerBodyRunClip==null)lowerBodyRunClip=Resources.Load<AnimationClip>("Animation/RodinLowerBody/Run");
            if(lowerBodyWalkClip==null)lowerBodyWalkClip=Resources.Load<AnimationClip>("Animation/RodinLowerBody/Walk");
            locomotionLegs[0]=leftThigh;locomotionLegs[1]=leftShin;
            locomotionLegs[2]=FindRigBone(girlVisual,"LeftFoot");
            locomotionLegs[3]=FindRigBone(girlVisual,"LeftToeBase","LeftToes","LeftToe");
            locomotionLegs[4]=rightThigh;locomotionLegs[5]=rightShin;
            locomotionLegs[6]=FindRigBone(girlVisual,"RightFoot");
            locomotionLegs[7]=FindRigBone(girlVisual,"RightToeBase","RightToes","RightToe");
            foreach(var leg in locomotionLegs)if(leg!=null)LocomotionLegCount++;
            actionPose=fullBodyMotion==null?new RodinActionPoseLayer(girlVisual.gameObject,lightActionProfile,heavyActionProfile):null;
            hammer = FindChild(girlVisual, "HammerPivot");
            girlRenderers = girlVisual.GetComponentsInChildren<Renderer>(true);
            girlColors = new Color[girlRenderers.Length];
            for (int i = 0; i < girlColors.Length; i++) girlColors[i] = girlRenderers[i].sharedMaterial.GetColor("_BaseColor");
            GroundAnchor = new GameObject("FreePlayerGroundAnchor_NoJump_NoYaw").transform;
            GroundAnchor.position = spawn;
            CameraRig = new GameObject("FreeCombat_RearCamera").AddComponent<RearFollowCameraRig>();
            CameraRig.collisionLayers = Physics.DefaultRaycastLayers;
            if (cameraProfile != null)
            {
                CameraRig.distance = cameraProfile.rearDistance; CameraRig.height = cameraProfile.rearHeight;
                CameraRig.lookAhead = cameraProfile.rearLookAhead; CameraRig.lookHeight = cameraProfile.rearLookHeight;
                CameraRig.fieldOfView = cameraProfile.rearFieldOfView;
                CameraRig.positionSmoothTime = cameraProfile.rearPositionSmoothTime;
                CameraRig.lateralSmoothTime = cameraProfile.rearLateralSmoothTime;
                CameraRig.motionPredictionTime = cameraProfile.rearMotionPredictionTime;
                CameraRig.collisionRecoveryTime = cameraProfile.rearCollisionRecoveryTime;
            }
            CameraRig.Initialize(GroundAnchor); CameraRig.ignoredRoot = PlayerRoot;
            bossImpact=gameObject.AddComponent<BossGroundImpactPresentation>();bossImpact.BindCamera(ActiveCamera,GroundAnchor);CameraRig.impactFeedback=bossImpact;
            var occlusion = CameraRig.gameObject.AddComponent<CameraWallOcclusion>();
            occlusion.camera = CameraRig.OutputCamera; occlusion.target = PlayerRoot;
            occlusion.includeFurniture = true; occlusion.neighboringWallSpan = 0;
            tutorialLead = CreateEnemy(new Vector3(-1.65f, 0, 3.1f), 0);
            if(encounterEnemyCount>=2 || EntranceTutorialConfigured) routeElite = CreateEnemy(new Vector3(1.9f, 0, 5.4f), 1);
            if(encounterEnemyCount>=3 || EntranceTutorialConfigured) routeBoss = CreateEnemy(new Vector3(0, 0, 8.0f), 2);

            audioSystem = gameObject.AddComponent<RhythmAudio>(); audioSystem.Initialize(); audioSystem.PrepareTrack(musicTrack);
            accentSource = gameObject.AddComponent<AudioSource>(); accentSource.playOnAwake = false;
            finisherSound = MakeAccent();
            grooveSource = gameObject.AddComponent<AudioSource>(); grooveSource.playOnAwake = false;
            grooveGainSound = MakeGrooveTone(false); grooveReadySound = MakeGrooveTone(true);
            whooshSound = MakeSwingSound(); heavyContactSound=MakeHeavyContact();
            swingSource=gameObject.AddComponent<AudioSource>();swingSource.playOnAwake=false;
            Attacks=new RhythmAttackSequencer(musicTrack.BeatTime,4)
            { ReferenceBeatDurations=referenceGroundCombat, HeavyCharge=UsesHeavyCharge?new HeavyChargeGate(Groove):null, OnBeatWindowSeconds=musicTrack.timingWindowSeconds, PerfectWindowSeconds=Math.Min(.06,musicTrack.timingWindowSeconds), MinimumWindupSeconds=.12, DirectLightContactSeconds=referenceGroundCombat?.10:0, HeavyMinimumWindupSeconds=.34, HeavyLeadBeats=referenceGroundCombat?1:0, HeavyRecoveryBeats=.78, HeavyMinimumRecoverySeconds=.40, HeavyNextLightReserveSeconds=.132 };
            Clock = new BeatClock(); Clock.Beat += OnBeat;
            audioSystem.BindBeatClock(Clock);
            if(useClockyardEnvironment)
            {
                encounter=new FreeDollEncounterDirector(this);
                encounter.TriggeredEvent+=()=>{Feedback="Watch the landing marks. Puppets are falling.";GameplayEvent?.Invoke("EncounterTriggered");};
                encounter.Landed+=enemy=>{Feedback="The puppets have landed. Strike on the beat.";GameplayEvent?.Invoke("EnemyLanded");};
            }
            firstBeatRig?.Bind(Clock,ActiveCamera,this); secondBeatRig?.Bind(Clock,ActiveCamera,this);
            ClockyardCandleAccents.Attach(this, firstBeatRig ? firstBeatRig.transform : null, secondBeatRig ? secondBeatRig.transform : null);
            hud = FreeCombatHud.Create(font);
            hud.BindEnemyHealth(this);
            impact = CombatImpactPresentation.Create(this, hud);
            combatHurtVoices = CombatHurtVoices.Attach(this);
            worldJudgments = WorldContactJudgment.Attach(this);
            CombatPerformancePresentation.Attach(this,hud);
            foreach (var bone in girlVisual.GetComponentsInChildren<Transform>(true))
            {
                switch (bone.name)
                {
                    case "LeftHand": leftFist = bone; break;
                    case "RightHand": rightFist = bone; break;
                    case "LeftFoot": kickFoot = bone; break;
                }
            }
            hud.StartRequested = StartRun; hud.RestartRequested = RestartRun; hud.PauseRequested = TogglePause;
            hud.ReturnToTitleRequested = ReturnToTitle;
            InitializeEntranceTutorial();
            if (autoStartOnLoad) StartRun();
            RenderHud();
        }

        public void StartRun() { if (!HasStarted) { ClearRunCheckpoint(); if (!BeginStoryIntroBeforeStart()) RestartRun(); } }

        public void RestartRun()
        {
            CancelStoryIntroForRestart();
            ResetRouteCameraPresentation(!firstDoorCheckpoint);
            if (Paused) { Paused = false; CameraRig.SetPaused(false); }
            Rules.Reset(); HasStarted = true; localTime = 0;
            contactEffects.Clear(); worldJudgments?.Clear(); WallImpacts = 0;
            ResetReplies(); ResetCombatPerformance(); Groove.Reset(); ResetLightCharge(); grooveMovement.Reset(); poweredAttackIds.Clear();
            PoweredHeavyCount = PoweredHeavyHitCount = LastAttackDamage = 0; LastKnockbackDistance = 0;
            grooveToast = ""; grooveToastUntil = -100;
            if (grooveSource != null) grooveSource.Stop();
            heavyGroundRing.Hide(); hud?.ResetPresentation();
            hurtAt = dodgeUntil = invulnerableUntil = ringUntil = finisherUntil = -100;
            bossLaunch?.Reset();bossImpact?.ResetPresentation();BossImpactCount=BossPlayerLaunchCount=0;
            bufferedDodge=false; nextDodgeAt = walkProgress = 0; requestedMove = Vector2.zero; externalMove = false; facing = Vector3.forward;
            AttackCount = FinisherCount = DodgeCount = SuccessfulDodges = HurtCount = MissedAttacks = 0;
            RunDefeatedCount = 0; LastDefeatHeal = 0;
            RequestedAttackCount=BufferedAttackCount=AttackContactCount=0; LastContactBeat=-1; LastContactErrorSeconds=0;
            visualAttack=null; visualHitstopUntil=attackApproachUntil=-100;
            ResetFlyingKickTravel();actionPose?.Reset();fullBodyMotion?.ResetMotion();
            locomotionSpeed=locomotionCycle=0;LastComboPhrase="";lastInputOnBeat=false;
            LocomotionBlend=0;LocomotionSamples=0;LastLocomotionDeltaDegrees=0;LocomotionSource="None";
            locomotionPhase=locomotionFrameDistance=0;locomotionClipSwitch=1;selectedLocomotionClip=null;
            if(swingSource!=null)swingSource.Stop();if(accentSource!=null)accentSource.Stop();
            Teleport(body, spawn); PlayerRoot.rotation = Quaternion.identity;
            girlVisual.localPosition = Vector3.zero; girlVisual.localRotation = Quaternion.identity; girlVisual.localScale = Vector3.one;
            if (pose != null) pose.RestoreBindPose();
            foreach (var enemy in enemies)
            {
                enemy.GuardIdle?.StopAndRestore();
                enemy.PuppetMotion?.ResetMotion();
                enemy.Health = enemy.MaxHealth; enemy.Telegraphing = false; enemy.ResolveBeat = -1;
                enemy.NextAttackBeat = 6 + enemies.IndexOf(enemy);
                enemy.HurtAt = enemy.DefeatedAt = enemy.SwingAt = -100;
                enemy.ResetPush();enemy.StaggerUntil=-100;
                enemy.DefeatDelay=0;enemy.HeavyReaction=enemy.UppercutReaction=false;enemy.Slam.Reset();enemy.BossStartedAt=-100;
                enemy.Body.enabled = true; Teleport(enemy.Body, enemy.Spawn);
                enemy.Root.rotation = Quaternion.identity; enemy.Visual.localScale = Vector3.one;
                enemy.Visual.localPosition = Vector3.zero;enemy.Visual.localRotation=Quaternion.identity;
                if(enemy.Arm!=null)enemy.Arm.localRotation = enemy.ArmRest;
                enemy.Warning.enabled = false; SetEnemyHealth(enemy);
            }
            GroundAnchor.position = spawn; CameraRig.ResetView(new Cell(0, 1));
            cameraYaw=cameraYawTarget=0;cameraPitch=cameraPitchTarget=18;cameraYawVelocity=cameraPitchVelocity=0;
            CameraRig.SetOrbitAngles(cameraYaw,cameraPitch);
            floorPulse.ResetPattern(); hitRing.enabled = false;
            double origin = AudioSettings.dspTime + .15;
            Clock.Start(musicTrack, origin); audioSystem.StartTrack(musicTrack, origin);ResetPursuitCombo();
            actionClockCursor=Clock.AudioElapsed;Attacks.Reset(actionClockCursor);
            Feedback = "";
            encounter?.Reset(); ResetCampaign(); ResetEntranceTutorial(); ResetGuidedLessons();
            RestoreFirstDoorCheckpoint();
            Physics.SyncTransforms(); GameplayEvent?.Invoke("Restart"); RenderHud();
        }

        bool returningToTitle;

        public void ReturnToTitle()
        {
            if (returningToTitle || (!HasStarted && !StoryIntroActive) || (!StoryIntroActive && !Paused && !Rules.Dead && !Rules.Won)) return;
            // Reload only the current concert. The studio film belongs to the application boot.
            var scene = gameObject.scene;
            if (!Application.CanStreamedLevelBeLoaded(scene.path)) return;
            returningToTitle = true;
            ClearRunCheckpoint();
            ReleaseMouseCapture();
            SceneManager.LoadSceneAsync(scene.path, LoadSceneMode.Single);
        }

        public void TogglePause()
        {
            if (ToggleStoryIntroPause()) return;
            if (!HasStarted || Rules.Dead || Rules.Won) return;
            if(!Paused) { bufferedDodge=false; guardBeat = -1; CancelAttackPipeline(); ClearGrooveIntent(); grooveSource.Stop(); if(phraseVoice!=null) phraseVoice.Stop(); }
            Paused = !Paused; Clock.SetPaused(Paused); audioSystem.Pause(Paused); CameraRig.SetPaused(Paused);
            GameplayEvent?.Invoke(Paused ? "Paused" : "Resumed");
            PauseTutorialTransition(Paused); PauseBossEntryTransition(Paused);
            if(Paused){entranceTutorial?.ClearFeedback();swingSource.Stop();accentSource.Stop();ReleaseMouseCapture();}
            else if (!TutorialCameraActive && !BossEntryTransitionActive) SyncLookFromCamera();
            requestedMove = Vector2.zero; RenderHud(); ApplyCursorPresentation();
        }

        // Test drivers and future input adapters use these same public paths as hardware input.
        public void SetMoveInput(Vector2 direction) { requestedMove = Vector2.ClampMagnitude(direction, 1); externalMove = true; }
        public void ClearMoveInput() { requestedMove = Vector2.zero; externalMove = false; }

        public bool SubmitAttack() => SubmitRhythmAttack(RhythmAttackKind.Light);
        public bool SubmitHeavyAttack() => SubmitRhythmAttack(RhythmAttackKind.Heavy);

        bool SubmitRhythmAttack(RhythmAttackKind kind)
        {
            if (TryConsumeLessonAttack(kind, out bool lessonAccepted))
            {
                if (kind == RhythmAttackKind.Heavy && CanAct()) RejectLockedHeavy();
                return lessonAccepted;
            }
            if(!CanAct()||IsDodging||PlayerLaunchActive)return false;
            // Use the same sequencer reservation policy before cancelling a pending O reply.
            if (kind == RhythmAttackKind.Heavy && !HeavyChargeReady) { RejectLockedHeavy(); return false; }
            double songTime=Math.Max(actionClockCursor,Clock.AudioElapsed);
            if (BeatHitPending && kind == RhythmAttackKind.Light) return ConfirmBeatHit(songTime);
            if (BeatHitResponseLocked || songTime < beatHitRecoveryUntil) return false;
            // Choosing P gives up an unconfirmed optional O response; both cannot settle on its beat.
            if (BeatHitPending) { ClearAttackReply(); fullBodyMotion?.CancelBeatHitBody(); }
            if (ActiveAttack != null && ActiveAttack.Finisher && !ActiveAttack.ContactOccurred) return false;
            var request=Attacks.Request(kind,songTime);actionClockCursor=songTime;
            if(request.Accepted)
            {
                fullBodyMotion?.CancelReceiving();
                combatHurtVoices?.NotifyAcceptedAttack(request);
                hud?.ReportAcceptedAttack(request.RequestedPlan, request.Buffered);
                if (kind == RhythmAttackKind.Heavy && request.Buffered) GameplayEvent?.Invoke("HeavyChargeReserved");
            }
            ProcessAttackEvents(request.Events);
            if(!request.Accepted)
            {
                if (request.Status == RhythmAttackRequestStatus.ChargeLocked) RejectLockedHeavy();
                else Feedback="Next move ready. Let this strike finish.";
                return false;
            }
            RequestedAttackCount++;
            if(request.Buffered){BufferedAttackCount++;Feedback=(kind==RhythmAttackKind.Heavy?"Heavy Kick":"Light Punch")+" queued for the end of this strike";GameplayEvent?.Invoke("AttackBuffered");}
            return true;
        }

        void ProcessAttackEvents(IReadOnlyList<RhythmAttackEvent> events)
        {
            foreach(var action in events)
            {
                var plan=action.Plan;
                if(action.Kind==RhythmAttackEventKind.Started)
                {
                    // No heavy action, voice, movement or combo may start without its accepted reservation.
                    if (UsesHeavyCharge && plan.Kind == RhythmAttackKind.Heavy && (Attacks.HeavyCharge == null || !Attacks.HeavyCharge.TryCommit(plan.Id)))
                    {
                        CancelAttackPipeline(); RejectLockedHeavy(); return;
                    }
                    if (GuidedLessonsActive && GuidedLessonStage == 2) lessonAttackIds.Add(plan.Id);
                    // A new direct O owns its own extension, never the previous punch's held impact pose.
                    if (plan.DirectLight) visualHitstopUntil = -100;
                    AttackCount++;visualAttack=plan;
                    TryBeginPursuit(plan);fullBodyMotion?.SelectHeavyVariant(plan);
                    if (plan.Kind == RhythmAttackKind.Heavy)
                    {
                        poweredAttackIds.Add(plan.Id); PoweredHeavyCount++;
                        if(UsesHeavyCharge) GameplayEvent?.Invoke("HeavyChargeSpent");
                        grooveToast = UsesHeavyCharge ? "Empowered Kick" : "Heavy Attack"; grooveToastUntil = localTime + 1.5f;
                        if(UsesHeavyCharge) GameplayEvent?.Invoke("PoweredHeavyStarted");
                    }
                    lastInputOnBeat=plan.OnBeat;
                    LastComboPhrase=plan.Phrase.Length>0?string.Join(" → ",plan.Phrase.ToCharArray()):plan.Kind==RhythmAttackKind.Heavy?"P":"O";
                    hud?.ReportStartedAttack(plan);
                    var aim=plan.Variant==RhythmAttackVariant.PursuitKick?pursuitTarget:FindAttackTarget((fullBodyMotion!=null?Mathf.Min(attackRange,.95f):attackRange)+.45f);
                    if(aim!=null)
                    {
                        Vector3 delta=aim.Root.position-PlayerRoot.position;delta.y=0;
                        Face(delta,true);
                        if(plan.Kind!=RhythmAttackKind.Heavy||fullBodyMotion==null||!fullBodyMotion.HasFlyingKickRootMotion)
                        {
                            float approach=Mathf.Min(attackApproachDistance,Mathf.Max(0,delta.magnitude-(fullBodyMotion!=null?.70f:1.05f)));
                            attackApproachVelocity=delta.normalized*(approach/.12f);attackApproachUntil=localTime+.12f;
                        }
                    }
                    if(plan.Kind==RhythmAttackKind.Heavy&&fullBodyMotion!=null&&fullBodyMotion.HasFlyingKickRootMotion)
                    {
                        attackApproachUntil=-100;flyingKickTravelPlan=plan.Id;flyingKickTravelFacing=facing;
                        flyingKickPreviousSourceTime=fullBodyMotion.ActiveHeavyTimes.x;
                        flyingKickPreviousOffset=fullBodyMotion.HeavyKickPlanarPosition(flyingKickPreviousSourceTime);
                    }
                    swingSource.pitch=plan.Kind==RhythmAttackKind.Heavy ? .78f:plan.SequenceStep==2?1.15f:1;
                    swingSource.PlayOneShot(whooshSound,plan.Kind==RhythmAttackKind.Heavy ? .16f:.11f);
                    Feedback = UsesHeavyCharge && PoweredAttackActive ? "Empowered kick · strike on the beat!" :
                        plan.Kind == RhythmAttackKind.Heavy ? "Heavy kick · strike on the beat" : "Light punch · strike now, keep the rhythm";
                    GameplayEvent?.Invoke(plan.Kind==RhythmAttackKind.Heavy?"HeavyStarted":"LightStarted");
                    GameplayEvent?.Invoke("AttackStarted");
                }
                else if(action.Kind==RhythmAttackEventKind.Contact)ResolveAttackContact(plan,action.SongTime);
                else if(action.Kind==RhythmAttackEventKind.Finished)
                {
                    if(plan.Kind==RhythmAttackKind.Heavy&&fullBodyMotion!=null)
                    {
                        ApplyFlyingKickTravel(plan,true);fullBodyMotion.CompleteHeavyKickPose(plan.Id);ResetFlyingKickTravel();
                    }
                    lessonAttackIds.Remove(plan.Id);FinishPursuit(plan);
                    poweredAttackIds.Remove(plan.Id);if(ReferenceEquals(visualAttack,plan))visualAttack=null;GameplayEvent?.Invoke("AttackFinished");
                }
                else if(action.Kind==RhythmAttackEventKind.Cancelled)
                {
                    if (poweredAttackIds.Remove(plan.Id) && !plan.ContactOccurred)
                    {
                        if(UsesHeavyCharge)
                        {
                            Groove.Refund(Groove.Capacity);
                            GameplayEvent?.Invoke("HeavyChargeReady");
                        }
                    }
                    lessonAttackIds.Remove(plan.Id);
                    visualAttack=null;attackApproachUntil=-100;ResetFlyingKickTravel();CancelPursuitCombo();GameplayEvent?.Invoke("AttackCancelled");
                }
            }
        }

        void ResolveAttackContact(RhythmAttackPlan plan,double scheduledContact)
        {
            if(Rules.Dead||Rules.Won)return;
            if (plan.Kind == RhythmAttackKind.Heavy && !poweredAttackIds.Contains(plan.Id)) return;
            if (lessonAttackIds.Contains(plan.Id)) { GameplayEvent?.Invoke("LessonPracticeContact"); return; }
            AttackContactCount++;LastContactBeat=plan.ContactBeat;
            LastContactErrorSeconds=Clock.AudioElapsed-scheduledContact;
            bool powered = UsesHeavyCharge && poweredAttackIds.Contains(plan.Id);
            bool fourth = referenceGroundCombat && CombatPerformanceRules.FourthBeatHeavy(plan.Kind == RhythmAttackKind.Heavy, plan.OnBeat, plan.ContactBeat, musicTrack.beatsPerBar);
            FreeEnemy target = plan.Variant==RhythmAttackVariant.PursuitKick?ResolvePursuitContact(plan):FindAttackTarget(plan.Kind == RhythmAttackKind.Heavy ? heavyAttackRange : attackRange);
            LastAttackDamage = 0; LastKnockbackDistance = 0; LastFourthBeatHeavy = LastCounterHit = false;
            bool linkedHeavy=IsLinkedHeavyFinish(plan);
            var result=Rules.ResolveSequencedAttack(plan.SequenceStep,plan.Kind==RhythmAttackKind.Heavy,
                plan.OnBeat,plan.Perfect,target!=null,linkedHeavy,plan.ContactBeat,plan.DirectLight?plan.Id:0);
            if(!result.Accepted)return;
            GameplayEvent?.Invoke("AttackContact");
            if(target==null){RecordPursuitContact(plan,null);chainHits=0;MissedAttacks++;PresentContact(null,plan.Kind==RhythmAttackKind.Heavy,UsesHeavyCharge&&powered,false,plan.SequenceStep,plan.OnBeat,plan.Perfect);Feedback="Miss · move closer and keep the rhythm";GameplayEvent?.Invoke("Miss");return;}
            bool counter = ConsumeCounter(target, plan);
            LastAttackDamage = result.Damage + (powered ? 2 : 0) +
                (referenceGroundCombat ? CombatPerformanceRules.Bonus(plan.OnBeat, plan.Perfect, fourth, counter) : 0);
            ObserveTutorialAttack(target, plan);
            target.Health=Mathf.Max(TutorialHealthFloor(target),target.Health-LastAttackDamage);RecordPursuitContact(plan,target);
            combatHurtVoices?.EnemyHurt(target,LastAttackDamage,plan.Kind==RhythmAttackKind.Heavy,target.Health==0);
            bool poiseBroken = ApplyPerformancePoise(target, plan, fourth, counter);
            bool resistsWindup = target.Telegraphing && (referenceGroundCombat ?
                (target.DesignId==1 || target.IsBoss) && !poiseBroken && !fourth && !counter : target.DesignId==1 && !target.Charging);
            bool chargeInterrupted = target.Charging && plan.OnBeat && !resistsWindup && !target.Slam.Active && !target.BossRushActive;
            bool preserveWindup = target.Telegraphing && (!plan.OnBeat || resistsWindup);
            bool committed = target.IsAlive && ((target.Charging && !plan.OnBeat) || target.Slam.Active || target.BossRushActive || resistsWindup);
            if (!committed) { target.HurtAt=localTime; target.PuppetMotion?.ClearLightChargeRecovery(); }
            GainLightCharge(plan);
            // This existing counter is also the guided lesson's ordinary-P completion contract.
            if (plan.Kind == RhythmAttackKind.Heavy) { PoweredHeavyHitCount++; if(UsesHeavyCharge) GameplayEvent?.Invoke("PoweredHeavyHit"); }
            bool strong=plan.Kind==RhythmAttackKind.Heavy;
            bool burst = powered || fourth || counter;
            float hitHold = CombatPerformanceRules.HitStop(strong, plan.OnBeat, plan.Perfect, fourth, counter);
            if (!committed)
            {
            if(!preserveWindup){target.Telegraphing=false;target.ResolveBeat=-1;target.Warning.enabled=false;}
            target.LightReactionDuration=plan.Perfect?.30f:plan.OnBeat?.24f:.09f;
            target.HeavyReaction=(strong||counter)&&plan.OnBeat;target.UppercutReaction=strong&&plan.OnBeat&&target.PuppetMotion!=null&&target.PuppetMotion.heavyHitClip!=null;target.Slam.Cancel();
            target.StaggerUntil=Mathf.Max(target.StaggerUntil,localTime+(strong&&!plan.OnBeat ? .18f : burst ? (float)musicTrack.Interval(plan.ContactBeat)*1.6f : strong ? (float)musicTrack.Interval(plan.ContactBeat)*1.1f : target.LightReactionDuration));
            if(target.UppercutReaction&&target.PuppetMotion!=null)target.StaggerUntil=Mathf.Max(target.StaggerUntil,localTime+target.PuppetMotion.HeavyHitDuration);
            if(!preserveWindup)target.NextAttackBeat=Mathf.Max(target.NextAttackBeat,plan.ContactBeat+(strong&&plan.OnBeat?3:plan.OnBeat?2:1));
            Vector3 away = Vector3.ProjectOnPlane(target.Root.position - PlayerRoot.position, Vector3.up);
            LastKnockbackDistance = fourth || powered ? heavyKnockbackDistance * 1.6f : counter ? heavyKnockbackDistance :
                strong ? (!plan.OnBeat ? .12f : Mathf.Min(plan.Perfect ? .55f : .42f,heavyKnockbackDistance)) :
                plan.Perfect ? lightKnockbackDistance*1.22727f : plan.OnBeat ? lightKnockbackDistance : .06f;
            float pushDuration = fourth ? .21f : strong ? .15f : .16f;
            float side = Vector3.Dot(target.Root.right, away.normalized);
            target.ReactionSide = Mathf.Abs(side) > .25f ? Mathf.Sign(side) :
                fullBodyMotion != null && fullBodyMotion.PunchSide == "Left" ? 1 : -1;
            target.HitHold = hitHold;
            target.BeginPush(away, LastKnockbackDistance, pushDuration, localTime + target.HitHold, true);
            if (chargeInterrupted)
            {
                target.ChargeInterruptions++; target.PhraseStep=target.IsBoss?2:0; target.HeavyStrike=false;
                // A light interruption has a one-beat opening; a heavy hit keeps its full native Receiving clip.
                if(!strong)target.UppercutReaction=false;
                float opening=(float)musicTrack.Interval(plan.ContactBeat);
                if(target.UppercutReaction&&target.PuppetMotion!=null)opening=Mathf.Max(opening,target.PuppetMotion.HeavyHitDuration);
                target.StaggerUntil=Mathf.Max(target.StaggerUntil,localTime+opening);
                target.NextAttackBeat=Math.Max(target.NextAttackBeat,plan.ContactBeat+Mathf.CeilToInt(opening/(float)musicTrack.Interval(plan.ContactBeat))+1);
                if (!strong && target.IsAlive) target.PuppetMotion?.BeginLightChargeRecovery(localTime,target.StaggerUntil);
                target.StrikeFX?.Interrupt(!strong && target.IsAlive); GameplayEvent?.Invoke("EnemyChargeInterrupted");
            }
            }
            else { LastKnockbackDistance=0; }
            if(strong)
            {
                accentSource.pitch = burst ? .82f : 1;
                accentSource.PlayOneShot(heavyContactSound, plan.OnBeat ? (burst ? .44f : .28f) : .12f);
            }
            audioSystem.Hit(plan.OnBeat,plan.Perfect);
            // A linked third strike opens the cue; it is not the confirmed Beat Hit itself.
            PresentPerformanceContact(target, fourth, counter);
            PresentContact(target, plan.Kind == RhythmAttackKind.Heavy, burst, false, plan.SequenceStep, plan.OnBeat, plan.Perfect, fourth, counter);
            if(linkedHeavy)GameplayEvent?.Invoke("LinkedHeavyFinish");
            // Freeze only the visual contact pose: the shared DSP music clock keeps running.
            frozenAttackPoseAge=.267f;visualHitstopUntil=localTime+hitHold;
            Feedback=counter ? "Counter!" : fourth ? "Fourth beat · crescendo!" : UsesHeavyCharge && powered ? "Empowered kick! Make room to move." :
                plan.Perfect?"Perfect · "+LastComboPhrase:plan.OnBeat?"On Beat · "+LastComboPhrase:"Hit · keep the combo going";
            GameplayEvent?.Invoke(plan.OnBeat?"OnBeatHit":"OffBeatHit");
            GameplayEvent?.Invoke(strong?"HeavyImpact":"LightImpact");
            RegisterComboHit(plan,target);
            SetEnemyHealth(target);
            if(target.Health==0) DefeatEnemy(target,strong,strong ? .15f : .16f);
        }

        void DefeatEnemy(FreeEnemy target, bool strong, float pushDuration)
        {
                if (target == null || target.DefeatedAt >= 0) return;
                RunDefeatedCount++;
                LastDefeatHeal = Rules.RestoreHealth(target.IsBoss || target.DesignId == 1 ? Rules.MaxHealth : 3);
                if (LastDefeatHeal > 0) GameplayEvent?.Invoke("DefeatHeal");
                target.DefeatedAt=localTime;target.DefeatDelay=target.UppercutReaction && target.PuppetMotion != null ? target.PuppetMotion.HeavyHitDuration : strong ? .18f : pushDuration;
                Feedback=ExitReady?"All puppets defeated · follow the warm light":"Puppet defeated · keep playing";
                if (ExitReady) { ClearGrooveIntent(); grooveToast = "Performance Complete"; grooveToastUntil = localTime + 1; }
                GameplayEvent?.Invoke("EnemyDefeated");
        }

        void CancelAttackPipeline()
        {
            ClearAttackReply(); fullBodyMotion?.CancelBeatHitBody();beatHitRecoveryUntil=-100;
            if(Attacks!=null)
            {actionClockCursor=Math.Max(actionClockCursor,Clock.AudioElapsed);ProcessAttackEvents(Attacks.Cancel(actionClockCursor));}
            visualAttack=null;visualHitstopUntil=attackApproachUntil=-100;ResetFlyingKickTravel();CancelPursuitCombo();
            actionPose?.Cancel(.04f);
        }

        void AdvanceAttackTimeline(double songTime)
        {
            // A public test/input adapter may request at the new DSP time just before Clock.Tick
            // emits its boundary. Its contacts have already advanced: never rewind the sequencer.
            if(songTime+1e-8<actionClockCursor)return;
            actionClockCursor=Math.Max(actionClockCursor,songTime);
            ProcessAttackEvents(Attacks.Tick(actionClockCursor));
        }

        public bool SubmitDodge(Vector2 direction)
        {
            if(DoorPromptAvailable)return false;
            if(ConsumeBeatStairDodge(direction,out bool jumped))return jumped;
            if (!OnboardingAbilitiesUnlocked || !CanAct() || IsDodging || PlayerLaunchActive) return false;
            if (localTime < nextDodgeAt)
            {
                if (nextDodgeAt-localTime > .10f) return false;
                bufferedDodge=true; bufferedDodgeDirection=direction; bufferedDodgeExpires=localTime+.12f;
                return true;
            }
            bufferedDodge=false;
            CaptureTutorialDodge();
            CapturePrecisionDodge();
            CancelAttackPipeline();fullBodyMotion?.CancelReceiving();
            Vector3 world = CameraSpaceDirection(direction);
            dodgeDirection = world.sqrMagnitude > .01f ? world.normalized : facing;
            dodgeUntil = localTime + .24f; invulnerableUntil = localTime + .38f; nextDodgeAt = localTime + .65f;
            int beat = Clock.NearestBeat(out double error);
            grooveMovement.ForceIntent(Clock.AudioElapsed, beat, Math.Abs(error) <= musicTrack.timingWindowSeconds,
                GrooveEligible(), PlayerPosition.x, PlayerPosition.z);
            DodgeCount++; Face(dodgeDirection, true); audioSystem.Jump(); Feedback = "Dodge · the music goes on";
            GameplayEvent?.Invoke("Dodge"); return true;
        }

        public bool SubmitDodge() { return SubmitDodge(externalMove ? requestedMove : Vector2.zero); }

        void TickBufferedDodge()
        {
            if (!bufferedDodge) return;
            if (!CanAct() || DoorPromptAvailable || PlayerLaunchActive || localTime>bufferedDodgeExpires)
            { bufferedDodge=false; return; }
            if (localTime>=nextDodgeAt) SubmitDodge(bufferedDodgeDirection);
        }

        bool CanAct() { return HasStarted && !Paused && !Rules.Won && !Rules.Dead && (GuidedLessonsActive ? GuidedLessonStage >= 1 : Clock.CurrentBeat >= 4) && !TutorialTransitionActive && !TutorialCameraActive && !BossEntryTransitionActive && !beatStairControlOwned; }

        void ReadSystemKeys(Keyboard keyboard)
        {
            if (keyboard == null || hud.ConsumedMenuInput) return;
            if (hud.MenuPage.Length != 0)
            {
                if (keyboard.escapeKey.wasPressedThisFrame) hud.BackMenu();
                else if (keyboard.upArrowKey.wasPressedThisFrame || keyboard.wKey.wasPressedThisFrame) hud.MoveMenu(-1);
                else if (keyboard.downArrowKey.wasPressedThisFrame || keyboard.sKey.wasPressedThisFrame) hud.MoveMenu(1);
                else if (keyboard.enterKey.wasPressedThisFrame || keyboard.numpadEnterKey.wasPressedThisFrame) hud.SubmitMenu();
                else if ((Rules.Won || Rules.Dead) && keyboard.rKey.wasPressedThisFrame) RestartRun();
                return;
            }
            if (keyboard.escapeKey.wasPressedThisFrame) TogglePause();
            else if (keyboard.rKey.wasPressedThisFrame) RestartRun();
        }

        void ReadAttackButtons(Keyboard keyboard, Mouse mouse)
        {
            if (keyboard != null)
            {
                if (keyboard.oKey.wasPressedThisFrame) SubmitAttack();
                else if (keyboard.pKey.wasPressedThisFrame) SubmitHeavyAttack();
            }
            // A click in the playfield can recapture camera look after focus loss.
            if (!mouseCaptured && mouse != null && mouse.leftButton.wasPressedThisFrame &&
                (EventSystem.current == null || !EventSystem.current.IsPointerOverGameObject()))
                CaptureMouseForCombat();
        }

        void Update()
        {
            if(Clock==null||Rules==null||returningToTitle)return;
            if(TickStoryIntro())return;
            if (!Paused) { if (!TutorialWorldFrozen) localTime += Mathf.Min(Time.unscaledDeltaTime, .1f); if (HasStarted) Clock.Tick(); }
            bool hardwareFocused=ReadHardwareInput&&CanReadHardware()&&Application.isFocused;
            if(mouseCaptured&&(!hardwareFocused||Paused||Rules.Dead||Rules.Won))ReleaseMouseCapture();
            var keyboard = hardwareFocused ? Keyboard.current : null;
            ReadSystemKeys(keyboard);
            if (returningToTitle) return;
            if (ReadTemporaryBossJump(keyboard)) return;
            TickDoorInteraction(keyboard);
            if (hud.ConsumedMenuInput)
            {
                hardwareFocused = false;
                keyboard = null;
            }
            if (!Paused)
            {
                TickTutorialTransition(); TickBossEntryTransition();
                TickGuidedLessons(keyboard);
                Vector2 move = externalMove ? requestedMove : Vector2.zero;
                if (keyboard != null && !externalMove)
                    move = Vector2.ClampMagnitude(new Vector2((keyboard.dKey.isPressed || keyboard.rightArrowKey.isPressed ? 1 : 0) - (keyboard.aKey.isPressed || keyboard.leftArrowKey.isPressed ? 1 : 0),
                        (keyboard.wKey.isPressed || keyboard.upArrowKey.isPressed ? 1 : 0) - (keyboard.sKey.isPressed || keyboard.downArrowKey.isPressed ? 1 : 0)), 1);
                if(keyboard!=null&&!externalMove&&(keyboard.leftShiftKey.isPressed||keyboard.rightShiftKey.isPressed))move*=.38f;
                PrepareRouteCamera();
                TickBeatStairRoute(move,keyboard);
                TickBeatStairLook(hardwareFocused);
                if (CanAct())
                {
                    Rules.ExpireChain(Clock.CurrentBeat + Clock.Phase);
                    TickReplies();
                    if (keyboard != null && keyboard.eKey.wasPressedThisFrame) SubmitParry();
                    if (keyboard != null && keyboard.spaceKey.wasPressedThisFrame && !DoorPromptAvailable) SubmitDodge(move);
                    TickBufferedDodge();
                    var mouse = hardwareFocused ? Mouse.current : null;
                    ReadAttackButtons(keyboard, mouse);
                    if(mouseCaptured&&mouse!=null)
                    {if(ignoreMouseDeltaFrames>0)ignoreMouseDeltaFrames--;else SetLookInput(mouse.delta.ReadValue());}
                    UpdateLookAngles();
                    AdvanceAttackTimeline(Clock.AudioElapsed);
                    ObserveGrooveIntent(move);
                    Vector3 beforeLessonMove = PlayerPosition;
                    MoveGirl(move);
                    ObserveLessonMovement(move, beforeLessonMove);
                    int? movementBeat = grooveMovement.ObservePosition(Clock.AudioElapsed, PlayerPosition.x, PlayerPosition.z, GrooveEligible());
                    // Movement keeps its animation tracker but never awards heavy-attack charge.
                }
                if (OnboardingAbilitiesUnlocked && !TutorialCameraActive && !BossEntryTransitionActive) TickBossSlamAttacks();
                if (OnboardingAbilitiesUnlocked && !BossEntryGateBlocksWave && !BeatStairArenaGrace) encounter?.Tick(CrossGuardMotionClock.FromClock(Clock,localTime),localTime);
                if(CanAct() && OnboardingAbilitiesUnlocked)
                {
                    ResolveEnemyStrikes(Clock.CurrentBeat);
                    TickEnemies();
                    TickConnectedRoute();
                    entranceTutorial?.Tick();
                    if (RouteGoalReached())
                    { CancelAttackPipeline();Rules.MarkWon(); Feedback = "Performance complete · exit reached"; audioSystem.Win(); GameplayEvent?.Invoke("Won"); }
                }
                if (!CanAct()) {ClearGrooveIntent();if(PlayerLaunchActive)bossLaunch.Tick(localTime);}
                if (!TutorialWorldFrozen) UpdateGirlPose((CanAct() || (beatStairControlOwned && !BeatStairJumpActive)) && (move.sqrMagnitude>.001f||BeatHitMovementOwned) && locomotionSpeed>.05f);
                TickGrooveVisual();
                if (!TutorialWorldFrozen) TickEnemyVisuals(); FlushContactEffects(); UpdateExit();
                if (hitRing != null) hitRing.enabled = localTime < ringUntil;
            }
            if (PlayerRoot != null) GroundAnchor.position = new Vector3(PlayerRoot.position.x, RouteGroundHeight(PlayerRoot.position), PlayerRoot.position.z);
            UpdateRouteCameraPose();
            TickLaserGallery();
            bossImpact?.Tick(Time.unscaledDeltaTime,Paused || TutorialWorldFrozen);
            UpdateScriptedCameraPriority(); RenderHud();
        }

        bool GrooveEligible()
        {
            if (!CanAct()) return false;
            foreach (var enemy in enemies)
            {
                if (!enemy.IsAlive || (Encounter != null && !Encounter.IsCombatActive(enemy)) ||
                    Vector3.Distance(enemy.Root.position, PlayerPosition) > grooveCombatRange) continue;
                if (HasCombatLineTo(enemy)) return true;
            }
            return false;
        }

        void ObserveGrooveIntent(Vector2 move)
        {
            // Ordinary movement input cannot borrow displacement from a dodge that ignores it.
            // ForceIntent owns an accepted dodge; ObservePosition still validates its travel.
            if (IsDodging) return;
            if(PlayerLaunchActive||PlayerReceivingActive){ClearGrooveIntent();return;}
            if(ActiveAttack!=null&&ActiveAttack.Kind==RhythmAttackKind.Heavy&&fullBodyMotion!=null&&fullBodyMotion.HasFlyingKickRootMotion)
            {ClearGrooveIntent();return;}
            // Compare player input directions, so orbiting the camera cannot mint an input edge.
            int beat = Clock.NearestBeat(out double error);
            grooveMovement.ObserveIntent(Clock.AudioElapsed, beat, Math.Abs(error) <= musicTrack.timingWindowSeconds,
                GrooveEligible(), move.x, move.y, PlayerPosition.x, PlayerPosition.z);
        }

        void ClearGrooveIntent()
        {
            if (Clock == null) return;
            grooveMovement.ObserveIntent(Clock.AudioElapsed, 0, false, false, 0, 0, PlayerPosition.x, PlayerPosition.z);
        }

        void TickGrooveVisual()
        {
            if (!HasStarted || Rules.Dead || Rules.Won) { heavyGroundRing.Hide(); return; }
            var heavy = visualAttack != null && visualAttack.Kind == RhythmAttackKind.Heavy ? visualAttack : null;
            if (heavy == null || heavy.ContactOccurred)
            {
                heavyGroundRing.Hide();
                return;
            }
            float wind = Mathf.Clamp01((float)((Clock.AudioElapsed - heavy.StartSongTime) /
                Math.Max(.0001, heavy.ContactSongTime - heavy.StartSongTime)));
            heavyGroundRing.Render(PlayerPosition, true, UsesHeavyCharge && PoweredAttackActive, wind, 0,
                Clock.Phase, UsesHeavyCharge ? (PoweredAttackActive ? Groove.Capacity : GrooveValue) : 0, Clock.AudioElapsed);
        }

        void MoveGirl(Vector2 move)
        {
            if(beatStairControlOwned)return;
            float dt = Mathf.Min(Time.unscaledDeltaTime, .05f);
            if(PlayerLaunchActive){bossLaunch.Tick(localTime);locomotionFrameDistance=locomotionSpeed=0;return;}
            if(PlayerReceivingActive){body.Move(Vector3.down*2*dt);locomotionFrameDistance=locomotionSpeed=0;return;}
            Vector3 velocity;
            if (IsDodging) velocity = dodgeDirection * (dodgeDistance / .24f);
            else
            {
                var active=ActiveAttack;
                float attackWeight=active==null?1:active.Kind==RhythmAttackKind.Heavy ? .3f:.6f;
                bool flying=active!=null&&active.Kind==RhythmAttackKind.Heavy&&fullBodyMotion!=null&&fullBodyMotion.HasFlyingKickRootMotion;
                velocity = flying||BeatHitMovementOwned?Vector3.zero:CameraSpaceDirection(move) * moveSpeed * attackWeight;
                if(move.sqrMagnitude>.01f&&active==null&&!BeatHitMovementOwned)Face(velocity,false);
                if(localTime<attackApproachUntil)velocity+=attackApproachVelocity;
            }
            Vector3 before=PlayerRoot.position;
            ApplyBeatHitApproach(dt);
            ApplyFlyingKickTravel(ActiveAttack,false);
            body.Move(ClampLessonTravel((velocity + Vector3.down * 2) * dt));
            locomotionFrameDistance=Vector3.ProjectOnPlane(PlayerRoot.position-before,Vector3.up).magnitude;
            if(IsDodging)locomotionFrameDistance=0;
            float actualSpeed=dt>.00001f?locomotionFrameDistance/dt:0;
            locomotionSpeed=Mathf.Lerp(locomotionSpeed,actualSpeed,1-Mathf.Exp(-dt*14));
            locomotionCycle+=locomotionSpeed*dt*(Mathf.PI*2/1.3f);
            walkProgress=Mathf.Repeat(locomotionCycle/Mathf.PI,1);
        }

        void ResetFlyingKickTravel()
        {
            flyingKickTravelPlan=-1;pursuitApproachConsumed=0;flyingKickPreviousSourceTime=0;flyingKickPreviousOffset=Vector3.zero;flyingKickTravelFacing=Vector3.zero;
        }

        void ApplyFlyingKickTravel(RhythmAttackPlan plan,bool completing)
        {
            if(plan==null||plan.Kind!=RhythmAttackKind.Heavy||fullBodyMotion==null||!fullBodyMotion.HasFlyingKickRootMotion||plan.Id!=flyingKickTravelPlan)return;
            float sourceTime=completing?fullBodyMotion.ActiveHeavyTimes.z:
                fullBodyMotion.ResolveHeavyKickVisualTime(plan,Clock.AudioElapsed,HeavyVisualAccent(plan),localTime<visualHitstopUntil,flyingKickPreviousSourceTime);
            var offset=fullBodyMotion.HeavyKickPlanarPosition(sourceTime);var delta=offset-flyingKickPreviousOffset;
            // Consume the requested source delta even when a wall blocks Move. No blocked distance is banked for later.
            flyingKickPreviousOffset=offset;flyingKickPreviousSourceTime=sourceTime;
            var right=Vector3.Cross(Vector3.up,flyingKickTravelFacing).normalized;
            // Ground approach and native motion occupy disjoint DSP intervals. One CC sweep consumes
            // their elapsed portions on a frame crossing takeoff; neither is applied a second time.
            float groundDelta=ConsumePursuitApproach(plan,completing?plan.EndSongTime:Clock.AudioElapsed);
            body.Move(right*delta.x+flyingKickTravelFacing*(delta.z+groundDelta));
        }

        Vector3 CameraSpaceDirection(Vector2 input)
        {
            Vector3 viewDirection=routeCameraOwned?Quaternion.Euler(0,cameraYaw,0)*Vector3.forward:ActiveCamera!=null?ActiveCamera.transform.forward:Vector3.forward;
            Vector3 forward=Vector3.ProjectOnPlane(viewDirection,Vector3.up).normalized;
            if(forward.sqrMagnitude<.001f)forward=Vector3.forward;
            Vector3 right=Vector3.Cross(Vector3.up,forward);
            return Vector3.ClampMagnitude(forward*input.y+right*input.x,1);
        }

        public void SetLookInput(Vector2 delta)
        {
            if (RouteCameraOwnsLook) return;
            if(float.IsNaN(delta.x)||float.IsInfinity(delta.x)||float.IsNaN(delta.y)||float.IsInfinity(delta.y))return;
            cameraYawTarget=Mathf.Repeat(cameraYawTarget+delta.x*mouseLookSensitivity,360);
            cameraPitchTarget=Mathf.Clamp(cameraPitchTarget-delta.y*mouseLookSensitivity,10,30);
        }

        public void SetCameraAngles(float yaw,float pitch,bool snap=false)
        {
            if(float.IsNaN(yaw)||float.IsInfinity(yaw)||float.IsNaN(pitch)||float.IsInfinity(pitch))return;
            cameraYawTarget=Mathf.Repeat(yaw,360);cameraPitchTarget=Mathf.Clamp(pitch,10,30);
            if(snap)
            {
                cameraYaw=cameraYawTarget;cameraPitch=cameraPitchTarget;cameraYawVelocity=cameraPitchVelocity=0;
                CameraRig.SetOrbitAngles(cameraYaw,cameraPitch);
            }
        }

        void UpdateLookAngles()
        {
            if (routeCameraOwned && routeCameraMode == 1) { CameraRig.SetOrbitAngles(90, 25); return; }
            float dt=Mathf.Min(Time.unscaledDeltaTime,.05f);
            cameraYaw=Mathf.SmoothDampAngle(cameraYaw,cameraYawTarget,ref cameraYawVelocity,.08f,Mathf.Infinity,dt);
            cameraPitch=Mathf.SmoothDamp(cameraPitch,cameraPitchTarget,ref cameraPitchVelocity,.08f,Mathf.Infinity,dt);
            CameraRig.SetOrbitAngles(cameraYaw,cameraPitch);
        }

        void SyncLookFromCamera()
        {
            if(ActiveCamera==null)return;
            cameraYaw=cameraYawTarget=ActiveCamera.transform.eulerAngles.y;
            float p=Mathf.DeltaAngle(0,ActiveCamera.transform.eulerAngles.x);
            cameraPitch=cameraPitchTarget=Mathf.Clamp(p,10,30);cameraYawVelocity=cameraPitchVelocity=0;
            ignoreMouseDeltaFrames=2;
        }

        void CaptureMouseForCombat()
        {
            // Scripted controls never take the user's pointer. Capture begins only on their click.
            if(!ReadHardwareInput||!Application.isFocused||!CanReadHardware())return;
            SyncLookFromCamera();mouseCaptured=true;ApplyCursorPresentation();
        }

        void ReleaseMouseCapture()
        {
            mouseCaptured=false;ApplyCursorPresentation();
        }

        void OnApplicationFocus(bool focused){if(!focused)ReleaseMouseCapture();else{SyncLookFromCamera();ApplyCursorPresentation();}}

        void Face(Vector3 direction, bool immediate)
        {
            direction.y = 0; if (direction.sqrMagnitude < .001f) return;
            facing = direction.normalized;
            Quaternion q = Quaternion.LookRotation(facing);
            PlayerRoot.rotation = immediate ? q : Quaternion.Slerp(PlayerRoot.rotation, q, 1 - Mathf.Exp(-Time.unscaledDeltaTime * 18));
        }

        FreeEnemy FindAttackTarget(float rangeOverride=-1)
        {
            FreeEnemy best = null; float closest = rangeOverride>0?rangeOverride:fullBodyMotion!=null?Mathf.Min(attackRange,.95f):attackRange;
            float minimumDot = Mathf.Cos(attackConeDegrees * .5f * Mathf.Deg2Rad);
            foreach (var enemy in enemies)
            {
                if (!enemy.IsAlive || (encounter!=null&&!encounter.IsCombatActive(enemy)) || !HasCombatLineTo(enemy)) continue;
                Vector3 offset = enemy.Root.position - PlayerRoot.position; offset.y = 0;
                float range = offset.magnitude;
                if (range <= closest && range > .001f && Vector3.Dot(facing, offset / range) >= minimumDot &&
                    !Physics.Linecast(PlayerRoot.position + Vector3.up * .6f, enemy.Root.position + Vector3.up * .6f, Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore))
                { best = enemy; closest = range; }
            }
            return best;
        }

        void TickEnemies()
        {
            float dt = Mathf.Min(Time.unscaledDeltaTime, .05f);
            foreach (var enemy in enemies)
            {
                if(encounter!=null&&!encounter.IsCombatActive(enemy))continue;
                UpdateEnemyStrikeFacing(enemy);
                if(enemy.IsBoss && TickBossRush(enemy,dt))continue;
                if (enemy.MovePush(localTime))
                {
                    if (enemy.WallPending)
                    {
                        enemy.WallPending = false; enemy.WallAt = localTime;
                        enemy.StaggerUntil = Mathf.Max(enemy.StaggerUntil, localTime + .36f);
                        impact.Wall(enemy.WallPoint, enemy.WallNormal);
                        WallImpacts++;
                        GameplayEvent?.Invoke("WallImpact");
                    }
                    continue;
                }
                if(!enemy.IsAlive){if(enemy.Body.enabled)enemy.Body.enabled=false;continue;}
                if(localTime<enemy.StaggerUntil||enemy.Slam.Active||!HasCombatLineTo(enemy))continue;
                if(encounter!=null){encounter.TickApproach(enemy,CrossGuardMotionClock.FromClock(Clock,localTime),localTime,dt);continue;}
                Vector3 offset = PlayerRoot.position - enemy.Root.position; offset.y = 0;
                if (offset.sqrMagnitude > .001f) enemy.Root.rotation = Quaternion.LookRotation(offset);
                if (!enemy.Telegraphing && offset.magnitude > 1.15f && offset.magnitude < 8.5f && localTime - enemy.HurtAt > .18f)
                    enemy.Body.Move((offset.normalized * .95f + Vector3.down * 2) * dt);
            }
        }

        void OnBeat(int beat)
        {
            floorPulse.SetBeat(beat,beat%4==0?1:.65f,beat%4==0);
            linkedPulse?.SetBeat(beat,beat%4==0?1:.65f,beat%4==0);
            if(beat>=4){bool combat=false;if(!Rules.Dead&&!Rules.Won)foreach(var e in enemies)if(e.IsAlive&&(encounter==null||encounter.IsCombatActive(e))&&Vector3.Distance(e.Root.position,PlayerRoot.position)<7&&HasCombatLineTo(e)){combat=true;break;}audioSystem.RequestCombatMix(combat);}
            if(beat<4||Rules.Dead||Rules.Won||TutorialTransitionActive||TutorialCameraActive||BossEntryTransitionActive||!OnboardingAbilitiesUnlocked)return;
            // Enemy contact resolves in Update after this frame's E/SPACE input and movement.
            AdvanceAttackTimeline(musicTrack.BeatTime(beat));if(Rules.Dead || EchoActive)return;
            foreach(var e in enemies)
            {
                if(!e.IsAlive||(encounter!=null&&!encounter.IsCombatActive(e))||e.Telegraphing||e.Slam.Active||localTime<e.StaggerUntil||beat<e.NextAttackBeat)continue;
                if(!HasCombatLineTo(e))continue;
                if(!PrepareTutorialStrike(e,beat))continue;
                if(e.IsBoss && BossDecisionLocked(e,beat))continue;
                if(TryEnterBossSecondPhase(e,beat))continue;
                if(e.IsBoss && !SelectBossAttack(e,beat))continue;
                if(e.IsBoss && e.PhraseStep==0){TryBeginBossRush(e,beat);continue;}
                bool boss=IsBossSlam(e);float range=boss?bossSlamStartRange:StrikeRadius(e)-.1f;
                if(Vector3.Distance(e.Root.position,PlayerRoot.position)>range)continue;
                e.Telegraphing=true;e.TelegraphStartBeat=beat;e.HeavyStrike=e.IsBoss ? e.PhraseStep==1||e.PhraseStep==2 : e.PhraseStep>=1;
                e.PuppetMotion?.SelectStrike(e.HeavyStrike,boss);
                BeginEnemyStrikeFacing(e);
                ShowAttackWarning(e, boss);
                if(boss){e.Slam.SourceStart=0;e.Slam.SourceImpact=e.PuppetMotion.attackContactTime;e.Slam.SourceEnd=e.PuppetMotion.attackClip.length;e.Slam.Begin(beat,musicTrack.BeatTime,Mathf.Max(2,bossWindupBeats),BossRecoveryBeats(e));e.BossStartedAt=localTime;e.ResolveBeat=e.Slam.ImpactBeat;e.NextAttackBeat=e.Slam.EndBeat;GameplayEvent?.Invoke("BossTelegraph");}
                else {e.ResolveBeat=beat+(e.IsBoss?BossStrikeWindup(e):e.HeavyStrike?2:1);e.NextAttackBeat=e.ResolveBeat+(e.IsBoss?1:e.HeavyStrike?3:1);GameplayEvent?.Invoke(e.HeavyStrike?"EnemyChargeStarted":"ParryReady");}
                audioSystem.KnockAt(e.Root.position);GameplayEvent?.Invoke("EnemyTelegraph");
            }
        }

        void ResolveEnemyStrikes(int beat)
        {
            if(beat<4||Rules.Dead||Rules.Won)return;
            foreach(var enemy in enemies)
            {
                if(!enemy.IsAlive||enemy.BossRushActive||IsBossSlam(enemy)||(encounter!=null&&!encounter.IsCombatActive(enemy))||!enemy.Telegraphing||beat<enemy.ResolveBeat)continue;
                int strikeBeat = enemy.ResolveBeat;
                bool inRange = EnemyStrikeContainsPlayer(enemy);
                if (inRange && (guardBeat != strikeBeat || IsUnblockable(enemy)) && localTime >= invulnerableUntil &&
                    Clock.AudioElapsed <= SongAt(strikeBeat) + musicTrack.timingWindowSeconds) continue;
                enemy.Telegraphing = false; enemy.ResolveBeat = -1; enemy.Warning.enabled = false; enemy.SwingAt = localTime;
                if (ResolvePrecisionDodge(enemy,strikeBeat))
                { enemy.StrikeFX?.Resolve(PuppetStrikeResult.Air); }
                else if (inRange && guardBeat == strikeBeat && !IsUnblockable(enemy))
                {
                    enemy.StaggerUntil = localTime + .55f;
                    OpenEcho(enemy, strikeBeat);
                    enemy.StrikeFX?.Resolve(PuppetStrikeResult.Guarded);
                }
                else if (inRange)
                {
                    bool hit = ReceiveEnemyHit(enemy, enemy.Root.position, false);
                    enemy.StrikeFX?.Resolve(hit ? PuppetStrikeResult.Hit : PuppetStrikeResult.Air);
                }
                else
                {
                    enemy.StrikeFX?.Resolve(PuppetStrikeResult.Air);
                    GameplayEvent?.Invoke("EnemyAttackMissed");
                }
                ObserveTutorialStrike(enemy,strikeBeat,inRange&&guardBeat==strikeBeat&&!IsUnblockable(enemy));
                if(TutorialPractice(enemy))enemy.NextAttackBeat=Math.Max(enemy.NextAttackBeat,beat+4);
                if(enemy.IsBoss) FinishBossOrdinaryAttack(enemy,false);
                else enemy.PhraseStep=(enemy.PhraseStep+1)%2;
                if (enemy.PhraseStep==0) enemy.NextAttackBeat=Math.Max(enemy.NextAttackBeat,beat+(IsTeachingEnemy(enemy)?4:enemy.IsBoss?BossRestBeats(enemy):3));
                if(Rules.Dead)return;
            }
        }

        bool IsBossSlam(FreeEnemy enemy)=>enemy.IsBoss&&enemy.PhraseStep==2&&enemy.PuppetMotion!=null&&enemy.PuppetMotion.bossJumpAttack;

        void ShowAttackWarning(FreeEnemy enemy, bool slam)
        {
            if (!slam && !enemy.HeavyStrike) { enemy.Warning.enabled = false; return; }
            float radius = slam ? bossSlamHitRadius : StrikeRadius(enemy);
            Vector3 center = enemy.Root.position;
            if (slam)
            {
                // Sample the same hand contact used for the actual landing. Restore the opening pose before rendering.
                center = BossGroundPoint(enemy);
                enemy.PuppetMotion.SamplePreset(2, 0);
            }
            enemy.Warning.transform.position = new Vector3(center.x, center.y + .035f, center.z);
            enemy.Warning.transform.localScale = new Vector3(radius, 1, radius);
            enemy.Warning.enabled = true;
        }

        Vector3 BossGroundPoint(FreeEnemy enemy)
        {
            enemy.PuppetMotion.SamplePreset(2, enemy.PuppetMotion.attackContactTime);
            var animator = enemy.PuppetMotion.modelAnimator;
            var left = animator.GetBoneTransform(HumanBodyBones.LeftHand);
            var right = animator.GetBoneTransform(HumanBodyBones.RightHand);
            Vector3 point = left != null && right != null ? (left.position + right.position) * .5f : enemy.Root.position;
            if (Physics.Raycast(point + Vector3.up * .4f, Vector3.down, out var hit, 4, Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore))
                return hit.point;
            return new Vector3(point.x, RouteGroundHeight(enemy.Root.position), point.z);
        }

        void TickBossSlamAttacks()
        {
            foreach(var e in enemies)
            {
                if(!e.Slam.Active)continue;
                if(!e.IsAlive||e.HurtAt>e.BossStartedAt||(!e.Telegraphing&&!e.Slam.ImpactConsumed)||(Rules.Dead&&!e.Slam.ImpactConsumed)){e.Slam.Cancel();e.Telegraphing=false;e.Warning.enabled=false;e.ResolveBeat=-1;continue;}
                var events=e.Slam.Tick(Clock.AudioElapsed);
                if((events&BossSlamEvents.Impact)!=0)
                {
                    e.Telegraphing=false;e.ResolveBeat=-1;e.Warning.enabled=false;e.SwingAt=localTime;
                    Vector3 point = BossGroundPoint(e);
                    BeginBossRecovery(e, true);
                    BossImpactCount++;bossImpact.Trigger(point,bossSlamHitRadius,1,e.Slam.Sequence*7919);GameplayEvent?.Invoke("BossLanding");
                    if(ResolvePrecisionDodge(e,e.Slam.ImpactBeat))
                    { e.StrikeFX?.Resolve(PuppetStrikeResult.Air); }
                    else if(Vector3.ProjectOnPlane(PlayerRoot.position-point,Vector3.up).magnitude<=bossSlamHitRadius &&
                        HasCombatLineToPoint(point,e.Root))
                    {
                        bool hit = ReceiveEnemyHit(e, point, true);
                        e.StrikeFX?.Resolve(hit ? PuppetStrikeResult.Hit : PuppetStrikeResult.Air);
                    }
                    else
                    {
                        e.StrikeFX?.Resolve(PuppetStrikeResult.Air);
                        GameplayEvent?.Invoke("EnemyAttackMissed");
                    }
                }
                if((events&BossSlamEvents.Finished)!=0){e.PuppetMotion.SamplePreset(2,e.PuppetMotion.attackClip.length);e.Telegraphing=false;e.Warning.enabled=false;e.ResolveBeat=-1;e.PhraseStep=3;e.HeavyStrike=false;e.NextAttackBeat=Math.Max(e.NextAttackBeat,Clock.CurrentBeat+1);}
            }
        }

        // Only unresolved ordinary strikes and boss impacts enter the shared damage path.
        bool ReceiveEnemyHit(FreeEnemy source,Vector3 impactPoint,bool launch)
        {
            if(Rules.Dead||Rules.Won||source!=null&&!HasCombatLineTo(source))return false;
            if(localTime<invulnerableUntil){SuccessfulDodges++;Feedback="Dodge successful · catch the next beat";GameplayEvent?.Invoke("DodgeSucceeded");return false;}
            counterOpening.Clear(); preciseDodgeTarget=null; preciseDodgeBeat=perfectGuardBeat=-1;
            // The entrance exercise can be retried in place; the rest of the level retains normal damage/death.
            int incomingDamage=source!=null&&source.HeavyStrike?2:1;
            if(TutorialPractice(source)&&Rules.Health<=incomingDamage)Rules.RestoreHealth(incomingDamage+1-Rules.Health);
            ClearEcho();CancelAttackPipeline();Rules.Hurt(incomingDamage);ClearGrooveIntent();
            combatHurtVoices?.PlayerHurt(source!=null&&source.HeavyStrike,Rules.Dead);
            grooveToast="";grooveToastUntil=localTime+1;HurtCount++;hurtAt=localTime;fullBodyMotion?.BeginReceiving(HurtCount);
            if(launch){Vector3 away=PlayerRoot.position-impactPoint;away.y=0;bossLaunch.Begin(localTime,away,bossLaunchCells*(floorPulse!=null?floorPulse.CellSize:1.2f),bossLaunchSeconds,bossLaunchHeight);BossPlayerLaunchCount++;}
            else if (source != null)
            {
                Vector3 away=PlayerRoot.position-impactPoint;away.y=0;
                bossLaunch.Begin(localTime,away,source.HeavyStrike?1.15f:.35f,source.HeavyStrike?.38f:.22f,.10f);
            }
            Feedback=launch?"Heavy impact · knocked back!":"Hurt · watch the wind-up and golden warnings";GameplayEvent?.Invoke("Hurt");
            if(Rules.Dead){Groove.Clear();Feedback="Silenced · press R to try again";audioSystem.Lose();GameplayEvent?.Invoke("Lost");}
            return true;
        }

        void UpdateGirlPose(bool moving)
        {
            if(fullBodyMotion!=null)
            {
                // The real full-body PlayableGraph is the sole skeleton writer. Legacy bind
                // restore, eight-leg sampling, hand curl and mallet action layers are bypassed.
                float visualYaw=fullBodyMotion.UpdateVisualHeading(PlayerRoot.rotation,Mathf.Min(Time.unscaledDeltaTime,.05f),visualAttack!=null?(float)(visualAttack.ContactSongTime-Clock.AudioElapsed):-1,localTime<visualHitstopUntil,IsDodging||PlayerReceivingActive||PlayerLaunchActive);
                girlVisual.localRotation=Quaternion.Euler(IsDodging&&!fullBodyMotion.HasNativeDodgeDetail?13:0,visualYaw,Rules.Dead&&!PlayerReceivingActive&&!fullBodyMotion.HasNativeDeathDetail?72:0);
                fullBodyMotion.SetHeadingIntent(facing,girlVisual.rotation);
                fullBodyMotion.EvaluateMotion(locomotionSpeed,locomotionFrameDistance,
                    moving&&locomotionFrameDistance>.00001f&&!IsDodging&&!Rules.Dead&&!PlayerReceivingActive&&!PlayerLaunchActive,
                    visualAttack,Clock.AudioElapsed,Time.unscaledDeltaTime,localTime-hurtAt,localTime<visualHitstopUntil,!Rules.Dead&&!IsDodging&&!PlayerReceivingActive&&!PlayerLaunchActive,CrossGuardMotionClock.FromClock(Clock,localTime),HeavyVisualAccent(visualAttack),HurtCount);
                locomotionFrameDistance=0;
                LocomotionBlend=fullBodyMotion.WalkWeight+fullBodyMotion.RunWeight;
                LocomotionSource=fullBodyMotion.State=="Walking"?"RodinWalking":fullBodyMotion.State=="Jogging"?"RodinJogging":fullBodyMotion.State=="GuardIdle"?"RodinGuardIdle":"RodinIdle";
                LocomotionSamples=fullBodyMotion.Samples;
                // CharacterController rests its physics root one skin width above the floor.
                // Compensate only the visual, preserving the physics and camera anchors.
                girlVisual.localPosition=Vector3.down*(body!=null?Mathf.Clamp(PlayerRoot.position.y-RouteGroundHeight(PlayerRoot.position),0,body.skinWidth):0)+Vector3.up*fullBodyMotion.DetailFloorLift;

                bool boxingHurt=localTime-hurtAt<.35f;
                for(int i=0;i<girlRenderers.Length;i++)
                {flash.Clear();if(boxingHurt)flash.SetColor("_BaseColor",Color.Lerp(Color.white,Palette.Accent,.6f*Mathf.Abs(Mathf.Sin((localTime-hurtAt)*30))));girlRenderers[i].SetPropertyBlock(flash);}
                return;
            }
            var active=visualAttack;
            bool realAction=actionPose!=null&&actionPose.CanPlay(active);
            double songTime=Clock.AudioElapsed;
            float sourceAge=-100,wind=0,recoil=0;
            bool heavy=active!=null&&active.Kind==RhythmAttackKind.Heavy;
            if(active!=null)
            {
                if(songTime<active.ContactSongTime)
                {
                    float u=Mathf.Clamp01((float)((songTime-active.StartSongTime)/Math.Max(.000001,active.ContactSongTime-active.StartSongTime)));
                    float turn=heavy ? .82f:.6f;
                    sourceAge=u<turn?Mathf.Lerp(0,.129f,Mathf.SmoothStep(0,1,u/turn)):
                        Mathf.Lerp(.129f,.267f,Mathf.SmoothStep(0,1,(u-turn)/(1-turn)));
                    wind=Mathf.Sin(u*Mathf.PI*.5f);
                }
                else
                {
                    float u=Mathf.Clamp01((float)((songTime-active.ContactSongTime)/Math.Max(.000001,active.EndSongTime-active.ContactSongTime)));
                    sourceAge=Mathf.Lerp(.267f,.459f,Mathf.SmoothStep(0,1,u));recoil=1-u;
                }
            }
            if(localTime<visualHitstopUntil){sourceAge=frozenAttackPoseAge;wind=0;recoil=1;}
            // Real extracted clips own locomotion legs when present; the pose driver still owns
            // hands, weapon socket and combat. It restores rest before the eight-leg blend below.
            if(pose!=null)pose.EvaluatePose(walkProgress,moving&&!IsDodging&&active==null&&!RodinLocomotionAvailable,
                realAction?-100:sourceAge,localTime-hurtAt);
            ApplyRodinLowerBody(moving&&active==null&&!IsDodging&&!Rules.Dead&&localTime-hurtAt>=.48f);
            if(hammer!=null&&!realAction)
            {
                float p=sourceAge>=0&&sourceAge<.46f?sourceAge/.46f:0;
                hammer.localRotation=Quaternion.Euler(sourceAge>=0?-Mathf.Sin(p*Mathf.PI)*110:0,0,0);
            }
            float speedN=Mathf.Clamp01(locomotionSpeed/Mathf.Max(.1f,moveSpeed));
            float gait=Mathf.Sin(locomotionCycle), roll=0,pitch=0,compress=0;
            if(useProceduralLocomotionFallback&&!RodinLocomotionAvailable&&pose!=null&&!IsDodging&&!Rules.Dead&&!realAction)
            {
                RotateRigBone(rightThigh,Vector3.right,-gait*21*speedN);
                RotateRigBone(leftThigh,Vector3.right,gait*21*speedN);
                RotateRigBone(rightShin,Vector3.right,Mathf.Max(0,-gait)*24*speedN);
                RotateRigBone(leftShin,Vector3.right,Mathf.Max(0,gait)*24*speedN);
                pitch=6*speedN;roll=Mathf.Sin(locomotionCycle*.5f)*2*speedN;
            }
            if(active!=null&&!realAction)
            {
                float side=active.SequenceStep==2?1:-1;
                roll=heavy?side*3*wind:side*(wind*7-recoil*4);
                pitch=heavy?-wind*11+recoil*12:recoil*4;
                compress=heavy?-.02f*wind+.01f*recoil:0;
                if(heavy&&pose!=null)
                {
                    RotateRigBone(rightThigh,Vector3.right,-wind*12);RotateRigBone(leftThigh,Vector3.right,-wind*12);
                    RotateRigBone(rightShin,Vector3.right,wind*24);RotateRigBone(leftShin,Vector3.right,wind*24);
                }
            }
            float locomotionBob=RodinLocomotionAvailable?Mathf.Abs(Mathf.Sin(locomotionPhase*Mathf.PI*(selectedLocomotionIsRun?4:2)))*.012f*LocomotionBlend:Mathf.Abs(gait)*.025f*speedN;
            // The final action layer owns body rotations only. It never writes root/prop
            // transforms, and preserves PoseDriver's local finger curl from above.
            actionPose?.Apply(realAction?active:null,songTime,Paused?0:Time.unscaledDeltaTime,
                localTime<visualHitstopUntil);
            float visualY=actionPose!=null&&actionPose.HasVisualPose?actionPose.VisualHeightOffset:
                compress+(active==null?locomotionBob:0);
            girlVisual.localPosition=new Vector3(0,visualY,0);
            girlVisual.localRotation=Quaternion.Euler(IsDodging?13:pitch,0,Rules.Dead?72:roll);
            bool hurt=localTime-hurtAt<.35f;
            for(int i=0;i<girlRenderers.Length;i++)
            {flash.Clear();if(hurt)flash.SetColor("_BaseColor",Color.Lerp(girlColors[i],Palette.Accent,.6f*Mathf.Abs(Mathf.Sin((localTime-hurtAt)*30))));girlRenderers[i].SetPropertyBlock(flash);}
        }

        void ApplyRodinLowerBody(bool allowLocomotion)
        {
            float dt=Mathf.Min(Time.unscaledDeltaTime,.05f);
            if(!RodinLocomotionAvailable)
            {
                LocomotionBlend=0;LocomotionSource=useProceduralLocomotionFallback?"ProceduralFallback":"Pose";
                LastLocomotionDeltaDegrees=0;locomotionFrameDistance=0;return;
            }
            bool running=selectedLocomotionClip==lowerBodyRunClip&&selectedLocomotionClip!=null;
            if(allowLocomotion)
            {
                // Hysteresis avoids toggling clips around a single speed threshold. The normalized
                // phase is shared across Run/Walk, so changing speed does not restart either clip.
                bool wantRun=lowerBodyRunClip!=null&&(lowerBodyWalkClip==null||
                    locomotionSpeed>runSelectionSpeed+(running?-.15f:.15f));
                var wanted=wantRun?lowerBodyRunClip:lowerBodyWalkClip;
                if(wanted==null){wanted=lowerBodyRunClip;wantRun=true;}
                if(wanted!=selectedLocomotionClip)
                {
                    bool hadPrevious=selectedLocomotionClip!=null&&LocomotionSamples>0;
                    for(int i=0;i<8;i++)locomotionSwitchFrom[i]=locomotionPreviousSample[i];
                    selectedLocomotionClip=wanted;selectedLocomotionIsRun=wantRun;
                    locomotionClipSwitch=hadPrevious?0:1;
                }
            }
            float target=allowLocomotion?Mathf.InverseLerp(.05f,.6f,locomotionSpeed):0;
            LocomotionBlend=Mathf.MoveTowards(LocomotionBlend,target,dt/Mathf.Max(.02f,lowerBodyBlendSeconds));
            if(selectedLocomotionClip==null){locomotionFrameDistance=0;LocomotionSource="Pose";return;}
            float distancePerClip=selectedLocomotionIsRun?runWorldDistancePerClip:walkWorldDistancePerClip;
            locomotionPhase=Mathf.Repeat(locomotionPhase+locomotionFrameDistance/Mathf.Max(.1f,distancePerClip),1);
            locomotionFrameDistance=0;
            locomotionClipSwitch=Mathf.MoveTowards(locomotionClipSwitch,1,dt/Mathf.Max(.02f,lowerBodyBlendSeconds));
            if(LocomotionBlend<=.0001f){LocomotionSource="Pose";LastLocomotionDeltaDegrees=0;return;}
            for(int i=0;i<8;i++)locomotionBefore[i]=locomotionLegs[i].localRotation;
            // These Resources clips have a native-verified whitelist of 32 quaternion curves on
            // these eight transforms only: no Hips, root, scale, hand or socket bindings.
            selectedLocomotionClip.SampleAnimation(girlVisual.gameObject,locomotionPhase*selectedLocomotionClip.length);
            LastLocomotionDeltaDegrees=0;
            for(int i=0;i<8;i++)
            {
                locomotionSampled[i]=locomotionLegs[i].localRotation;
                var sample=locomotionClipSwitch<1?Quaternion.Slerp(locomotionSwitchFrom[i],locomotionSampled[i],locomotionClipSwitch):locomotionSampled[i];
                locomotionPreviousSample[i]=sample;
                LastLocomotionDeltaDegrees=Mathf.Max(LastLocomotionDeltaDegrees,Quaternion.Angle(locomotionBefore[i],sample));
                locomotionLegs[i].localRotation=Quaternion.Slerp(locomotionBefore[i],sample,LocomotionBlend);
            }
            LocomotionSamples++;LocomotionSource=selectedLocomotionIsRun?"RodinRun":"RodinWalk";
        }

        void RotateRigBone(Transform bone,Vector3 axis,float degrees)
        {
            // EvaluatePose restores rest every frame; this overlay never accumulates rotations.
            if(bone!=null)bone.rotation=Quaternion.AngleAxis(degrees,girlVisual.TransformDirection(axis))*bone.rotation;
        }

        void PresentContact(FreeEnemy target, bool heavy, bool powered, bool beatHit, int step, bool onBeat, bool perfect, bool fourth = false, bool counter = false)
        {
            RecordTutorialContact(target);
            bool left = fullBodyMotion == null || fullBodyMotion.PunchSide == "Left";
            contactEffects.Enqueue((target, heavy, powered, beatHit, step, target != null && !target.IsAlive, left, onBeat, perfect, fourth, counter));
        }

        void FlushContactEffects()
        {
            while (contactEffects.Count > 0)
            {
                var hit = contactEffects.Dequeue();
                hud.ReportContactFeedback(hit.target != null, hit.onBeat, hit.perfect, hit.heavy, hit.powered, hit.beatHit, hit.killed, Clock.AudioElapsed, hit.step);
                Transform limb = hit.beatHit ? (hit.left ? leftFist : rightFist) : hit.heavy ? kickFoot : hit.left ? leftFist : rightFist;
                if (hit.target == null)
                {
                    Vector3 tip = limb != null ? limb.position : PlayerPosition + Vector3.up * .7f + facing * .5f;
                    if (HasNearbyCombatEnemy()) worldJudgments.Miss(tip);
                    continue;
                }
                Vector3 direction = Vector3.ProjectOnPlane(hit.target.Root.position - PlayerPosition, Vector3.up).normalized;
                var capsule = hit.target.Body;
                Vector3 point = hit.target.Root.position + Vector3.up * capsule.height * .58f - direction * capsule.radius;
                if (limb != null && capsule.enabled)
                    point = capsule.ClosestPoint(limb.position);
                LastImpactPoint = point;
                worldJudgments.Hit(point, hit.onBeat, hit.perfect, hit.killed || hit.beatHit, hit.beatHit || (hit.killed && ExitReady), hit.target.Root);
                impact.Strike(hit.target, point, direction, hit.heavy, hit.powered, hit.beatHit, hit.killed, hit.step, hit.onBeat, hit.perfect, true, hit.fourth, hit.counter);
            }
        }

        void TickEnemyVisuals()
        {
            foreach (var enemy in enemies)
            {
                if(encounter!=null&&!encounter.IsCombatActive(enemy))continue;
                if (enemy.Warning.enabled && enemy.ResolveBeat >= 0 && Clock.AudioElapsed >= musicTrack.BeatTime(enemy.ResolveBeat))
                    enemy.Warning.enabled = false;
                if (enemy.PuppetMotion == null && enemy.DefeatedAt > -50 && localTime-enemy.DefeatedAt>=enemy.DefeatDelay)
                {enemy.GuardIdle?.StopAndRestore();enemy.Visual.localScale=Vector3.one*(1-Mathf.Clamp01((localTime-enemy.DefeatedAt-enemy.DefeatDelay)/.3f));continue;}
                float reactionDuration=enemy.HeavyReaction ? .32f:enemy.LightReactionDuration;
                float hurt=Mathf.Clamp01(1-(localTime-enemy.HurtAt)/reactionDuration);
                if(enemy.PuppetMotion != null)
                {
                    enemy.Visual.localScale=Vector3.one;
                    float wallAge = Mathf.Clamp01((localTime - enemy.WallAt) / .36f);
                    float wallRebound = Mathf.Sin(Mathf.PI * wallAge) * (1 - wallAge);
                    float sideTilt = enemy.IsAlive ? Mathf.Sin(Mathf.PI * (1 - hurt)) * enemy.ReactionSide * (enemy.HeavyReaction ? 14 : 7) : 0;
                    enemy.Visual.localRotation = Quaternion.Euler(wallRebound * 17, sideTilt * .5f, sideTilt);
                    enemy.Visual.localPosition=new Vector3(0,encounter!=null?encounter.VisualBaseOffset(enemy):-Mathf.Clamp(enemy.Root.position.y,0,enemy.Body.skinWidth),0);
                    float puppetStepPhase=1;int puppetHalfCycle=0;
                    bool puppetStepping=encounter!=null&&encounter.TryGetStepVisual(enemy,out puppetStepPhase,out puppetHalfCycle);
                    float sinceContact = Mathf.Max(0, localTime - enemy.HurtAt);
                    float hurtSample = enemy.HurtAt + Mathf.Min(sinceContact, enemy.HitHold) - .045f;
                    enemy.PuppetMotion.LightHitDuration=enemy.LightReactionDuration;
                    enemy.PuppetMotion.TickMotion(localTime,Mathf.Min(Time.unscaledDeltaTime,.1f),
                        CrossGuardMotionClock.FromClock(Clock,localTime),puppetStepping,puppetStepPhase,puppetHalfCycle,
                        enemy.Telegraphing,EnemyTelegraphProgress(enemy),enemy.SwingAt,enemy.HurtAt > -50 ? hurtSample : enemy.HurtAt,enemy.DefeatedAt,enemy.IsAlive,
                        enemy.RecoilTravel,enemy.RecoilTargetDistance,enemy.RecoilBackwardWeight,enemy.UppercutReaction,enemy.UppercutReaction?enemy.DefeatDelay:0,enemy.Slam.Active?enemy.Slam.SourceTime(Clock.AudioElapsed):-1,enemy.HurtAt);
                }
                else
                {
                enemy.Visual.localScale = new Vector3(1 + hurt * .16f, 1 - hurt * .12f, 1 + hurt * .12f);
                enemy.Visual.localPosition = new Vector3(0, encounter!=null?encounter.VisualBaseOffset(enemy):-Mathf.Clamp(enemy.Root.position.y,0,enemy.Body.skinWidth), -hurt * (enemy.HeavyReaction ? .13f:.07f));
                enemy.Visual.localRotation=Quaternion.Euler(-hurt*(enemy.HeavyReaction?24:8),0,0);
                float swing = Mathf.Sin(Mathf.Clamp01((localTime - enemy.SwingAt) / .24f) * Mathf.PI);
                bool crossEligible=enemy.IsAlive&&!enemy.Telegraphing&&localTime-enemy.SwingAt>=.24f&&
                    localTime-enemy.HurtAt>=reactionDuration&&localTime>=enemy.KnockbackUntil&&localTime>=enemy.StaggerUntil;
                float stepPhase=1;int halfCycle=0;
                bool stepping=encounter!=null&&encounter.TryGetStepVisual(enemy,out stepPhase,out halfCycle);
                bool crossOwns=enemy.GuardIdle!=null&&enemy.GuardIdle.TickMotion(crossEligible,Time.unscaledDeltaTime,
                    CrossGuardMotionClock.FromClock(Clock,localTime),stepping,stepPhase,halfCycle);
                if(!crossOwns)enemy.Arm.localRotation = enemy.ArmRest * Quaternion.Euler(enemy.Telegraphing ? -75 : swing * 95, 0, 0);
                }
                for (int i = 0; i < enemy.Renderers.Length; i++)
                {
                    flash.Clear();
                    if (hurt > 0) flash.SetColor("_BaseColor", Color.Lerp(enemy.Colors[i], Palette.Text, hurt * .8f));
                    else if (enemy.Telegraphing) flash.SetColor("_BaseColor", Color.Lerp(enemy.Colors[i], IsUnblockable(enemy)?new Color(1f,.32f,.17f):new Color(1f,.72f,.30f), (enemy.HeavyStrike?.36f:.20f)+.10f*Mathf.Exp(-Clock.Phase*7)));
                    enemy.Renderers[i].SetPropertyBlock(flash);
                }
            }
        }

        void RenderHud()
        {
            if (hud == null || Rules == null || Clock == null) return;
            snapshot.Mode = StoryIntroActive ? (Paused ? "Paused" : "Cinematic") : !HasStarted ? "Ready" : Paused ? "Paused" : BossEntryTransitionActive ? "Cinematic" : Rules.Won ? "Won" : Rules.Dead ? "Lost" : Clock.CurrentBeat < 4 ? "CountIn" : "Running";
            snapshot.Feedback = Feedback;
            snapshot.Music = musicTrack; snapshot.SongTime = Clock.AudioElapsed;
            snapshot.CombatEngaged = GrooveEligible();
            snapshot.GrooveValue = Groove.Value; snapshot.GrooveCapacity = Groove.Capacity;
            snapshot.GrooveFull = UsesHeavyCharge && Groove.Full; snapshot.PoweredAttackActive = UsesHeavyCharge && PoweredAttackActive;
            snapshot.GrooveToast = localTime < grooveToastUntil ? grooveToast : "";
            snapshot.Goal = encounter!=null&&!encounter.Triggered?"Pass through the arch into the courtyard":encounter!=null&&!encounter.AllLanded?"Watch the floor · puppets incoming":ExitReady ? "All clear · follow the warm light to the exit" : "Puppets defeated " + (TotalEnemies - AliveEnemies) + "/" + TotalEnemies + " · O light / P heavy · O-O-O or O-O-P";
            snapshot.Goal = RouteObjective(snapshot.Goal);
            snapshot.BeatIndex = Clock.CurrentBeat; snapshot.BeatPhase = Clock.Phase;
            snapshot.Health = Rules.Health; snapshot.MaxHealth = Rules.MaxHealth;
            snapshot.DefeatedCount = RunDefeatedCount; snapshot.EnemyCount = RunEnemyCount;
            var active=ActiveAttack;
            snapshot.ComboStep = active!=null?active.SequenceStep:Rules.ComboStep;snapshot.BestChain=Rules.BestChain;
            snapshot.ActionActive=active!=null;
            snapshot.ActionName=active==null?"Idle":active.Kind==RhythmAttackKind.Heavy?(active.Finisher?"Heavy Finisher":"Heavy Kick"):active.SequenceStep==2?"Light II":"Light I";
            snapshot.ActionPhase=active==null?"Idle":!active.ContactOccurred?"Wind-up":Clock.AudioElapsed<active.ContactSongTime+.045?"Impact":"Recovery";
            snapshot.BufferedAction=Attacks.BufferedKind.HasValue?(Attacks.BufferedKind.Value==RhythmAttackKind.Heavy?"Heavy Kick":"Light Punch"):"";
            snapshot.ComboPhrase=LastComboPhrase;snapshot.LastInputOnBeat=lastInputOnBeat;
            snapshot.ActionBeats=active!=null&&active.Kind==RhythmAttackKind.Heavy?2:1;
            snapshot.ContactInSeconds=active==null?-1:Mathf.Max(0,(float)(active.ContactSongTime-Clock.AudioElapsed));
            snapshot.ActionProgress=(float)Attacks.Progress;
            snapshot.Bpm = musicTrack.bpm; snapshot.ElapsedSeconds = (float)Math.Max(0, Clock.AudioElapsed - musicTrack.BeatTime(4));
            PopulateTutorialSnapshot(snapshot);
            snapshot.Finisher = localTime < finisherUntil; hud.Render(snapshot);
        }

        FreeEnemy CreateEnemy(Vector3 position, int index, int design = -1)
        {
            int prefabDesign = design < 0 ? index : design;
            var root = new GameObject("FreeDoll_" + index).transform; root.position = position;
            root.gameObject.layer = 2;
            var e = new FreeEnemy { DesignId=prefabDesign,Root=root,Spawn=position,Body=AddBody(root.gameObject,.26f,1.1f),NextAttackBeat=6+index,MaxHealth=enemyMaxHealth,Health=enemyMaxHealth };
            e.Visual = ActorFactory.CreatePuppetTroupe(root, prefabDesign);
            e.PuppetMotion = e.Visual.GetComponent<PuppetTroupeMotionDriver>();
            e.PlaysDrumPhrase = prefabDesign == 1;
            e.IsBoss=prefabDesign==2&&e.PuppetMotion!=null&&e.PuppetMotion.role.StartsWith("Boss",StringComparison.OrdinalIgnoreCase);
            if(e.PuppetMotion!=null)
            {
                e.Body.height=e.PuppetMotion.modelHeight;
                e.Body.center=Vector3.up*(e.Body.height*.5f);
                e.Body.radius=e.PuppetMotion.bodyRadius;
            }
            else
            {
                e.GuardIdle = DollCrossIdleMotionDriver.Attach(e.Visual.gameObject,root);
                e.Arm = e.GuardIdle.RightAttackPivot; e.ArmRest = e.Arm.localRotation;
            }
            foreach(var t in e.Visual.GetComponentsInChildren<Transform>(true))t.gameObject.layer=2;
            e.Renderers = e.Visual.GetComponentsInChildren<Renderer>(); e.Colors = new Color[e.Renderers.Length];
            for (int i = 0; i < e.Renderers.Length; i++) e.Colors[i] = e.Renderers[i].sharedMaterial.GetColor("_BaseColor");
            e.MaxHealth=RouteEnemyHealth(e);e.Health=e.MaxHealth;
            e.Pips = new Renderer[e.MaxHealth];
            var health = new GameObject("FreeDollHealth_"+e.MaxHealth+"HP").transform; health.SetParent(root, false);
            for(int i=0;i<e.Pips.Length;i++)e.Pips[i]=PrimitiveFactory.Create("HP_"+i,PrimitiveType.Cube,health,
                new Vector3((i-(e.Pips.Length-1)*.5f)*.075f,e.HeadHeight,0),new Vector3(.06f,.055f,.04f),hpFull).GetComponent<Renderer>();
            e.Warning = MakeRing("EnemyAttackWarning", root, warningMaterial, 1f, .025f);
            e.Warning.transform.localPosition = Vector3.up * .035f; e.Warning.enabled = false;
            EnemyAttackScoreWarning.Attach(this, e, prefabDesign);
            e.StrikeFX = PuppetStrikePresentation.Attach(this, e);
            enemies.Add(e);
            return e;
        }

        void SetEnemyHealth(FreeEnemy e) { for (int i = 0; i < e.Pips.Length; i++) { e.Pips[i].sharedMaterial = i < e.Health ? hpFull : hpEmpty; e.Pips[i].enabled = e.IsAlive; } }

        void ShowHitRing(Vector3 at, bool finisher, bool powered = false)
        {
            hitRing.transform.position = at; hitRing.transform.rotation = Quaternion.Euler(90, 0, 0);
            hitRing.transform.localScale = Vector3.one * (powered ? 1.8f : finisher ? 1.45f : .8f);
            hitRing.startWidth = hitRing.endWidth = powered ? .085f : finisher ? .07f : .035f;
            Color color = powered ? Palette.Accent : Palette.Text;
            flash.Clear(); flash.SetColor("_BaseColor", color); flash.SetColor("_EmissionColor", color * (powered ? 2 : 1.3f));
            hitRing.SetPropertyBlock(flash);
            ringUntil = localTime + (powered ? .23f : finisher ? .18f : .10f); hitRing.enabled = true;
        }

        void UpdateExit()
        {
            if (exitPanel == null) return;
            flash.Clear(); flash.SetColor("_BaseColor", ExitReady ? Palette.Success : Palette.WoodLight);
            flash.SetColor("_EmissionColor", ExitReady ? Palette.Success * 2 : Palette.Accent * .25f); exitPanel.SetPropertyBlock(flash);
        }

        void BuildEnvironment()
        {
            if (useClockyardEnvironment)
            {
                hpFull = Mat("FreeEnemyHP", Palette.Accent, .35f); hpEmpty = Mat("FreeEnemyHPEmpty", Palette.Shadow);
                warningMaterial = Mat("FreeWarning", Palette.Hex("CD7945"), 1.25f); ringMaterial = Mat("FreeImpact", Palette.Text, 1.3f);
                var yard = ClockyardEnvironment.BuildFree(out exitPanel);
                BuildConnectedClockyard(yard);
                floorPulse = yard.GetComponent<FloorPulse>();
                hitRing = MakeRing("FreeImpactRing", yard.transform, ringMaterial, .45f, .04f); hitRing.enabled = false;
                return;
            }
            var room = new GameObject("FreeCombatRoom_Independent").transform;
            Material floorMat = Mat("FreeFloor", Palette.Floor, .001f), wall = Mat("FreeWall", Palette.Wall), wood = Mat("FreeWood", Palette.Wood), trim = Mat("FreeTrim", Palette.Trim);
            Material gold = Mat("FreeWarmLight", Palette.Accent, 2), blue = Mat("FreeCoolWindow", Palette.Cool, 1);
            hpFull = Mat("FreeEnemyHP", Palette.Accent, .35f); hpEmpty = Mat("FreeEnemyHPEmpty", Palette.Shadow);
            warningMaterial = Mat("FreeWarning", Palette.Hex("CD7945"), 1.25f); ringMaterial = Mat("FreeImpact", Palette.Text, 1.3f);
            var floor = new GameObject("ContinuousWoodFloor_FreeMovement", typeof(MeshFilter), typeof(MeshRenderer)); floor.transform.SetParent(room, false);
            var mesh = new Mesh { name = "FreeCombatFloor_WorldUV" };
            mesh.vertices = new[] { new Vector3(-6, 0, -6), new Vector3(-6, 0, 12), new Vector3(6, 0, 12), new Vector3(6, 0, -6) };
            mesh.uv = new[] { new Vector2(-6 / 6.4f, -6 / 6.4f), new Vector2(-6 / 6.4f, 12 / 6.4f), new Vector2(6 / 6.4f, 12 / 6.4f), new Vector2(6 / 6.4f, -6 / 6.4f) };
            mesh.triangles = new[] { 0, 1, 2, 0, 2, 3 }; mesh.RecalculateNormals(); mesh.RecalculateBounds();
            floor.GetComponent<MeshFilter>().sharedMesh = mesh; floor.GetComponent<Renderer>().sharedMaterial = floorMat;
            floorPulse = room.gameObject.AddComponent<FloorPulse>(); floorPulse.Configure(new[] { floor.GetComponent<Renderer>() }, 1.2f);
            Box("FreeFloorFoundation", room, new Vector3(0, -.17f, 3), new Vector3(12, .3f, 18), wood, true);
            Box("WallSegment_FreeSouth", room, new Vector3(0, 1.8f, -6.15f), new Vector3(12.3f, 3.6f, .3f), wall, true);
            Box("WallSegment_FreeWest", room, new Vector3(-6.15f, 1.8f, 3), new Vector3(.3f, 3.6f, 18), wall, true);
            Box("WallSegment_FreeEast", room, new Vector3(6.15f, 1.8f, 3), new Vector3(.3f, 3.6f, 18), wall, true);
            Box("WallSegment_FreeNorthLeft", room, new Vector3(-3.6f, 1.8f, 12.15f), new Vector3(4.8f, 3.6f, .3f), wall, true);
            Box("WallSegment_FreeNorthRight", room, new Vector3(3.6f, 1.8f, 12.15f), new Vector3(4.8f, 3.6f, .3f), wall, true);
            Box("FreeNorthBoundary", room, new Vector3(0, 1.8f, 12.15f), new Vector3(2.4f, 3.6f, .3f), trim, true);
            Box("BC1_FreePianoBody", room, new Vector3(-4.8f, .95f, 3.2f), new Vector3(1.6f, 1.9f, 3.5f), wood, true);
            Box("FreePianoKeyboard", room, new Vector3(-3.9f, .85f, 3.2f), new Vector3(.45f, .14f, 3.2f), Mat("FreeIvory", Palette.Paper));
            for (int i = 0; i < 14; i++) Box("FreePianoKey_" + i, room, new Vector3(-3.8f, .95f, 1.75f + i * .22f), new Vector3(.23f, .055f, .08f), wood);
            Box("BC1_FreeCabinet", room, new Vector3(5.1f, .65f, 6.3f), new Vector3(1.2f, 1.3f, 3.1f), wood, true);
            Box("BC1_FreeBench", room, new Vector3(-4.8f, .35f, -.9f), new Vector3(1.1f, .7f, 1.5f), wood, true);
            Box("FreeExitFrameLeft", room, new Vector3(-1.25f, 1.4f, 11.85f), new Vector3(.2f, 2.8f, .2f), gold);
            Box("FreeExitFrameRight", room, new Vector3(1.25f, 1.4f, 11.85f), new Vector3(.2f, 2.8f, .2f), gold);
            Box("FreeExitFrameTop", room, new Vector3(0, 2.85f, 11.85f), new Vector3(2.7f, .2f, .2f), gold);
            exitPanel = Box("FreeExit_WarmGoal", room, new Vector3(0, 1.4f, 11.94f), new Vector3(2.2f, 2.6f, .06f), Mat("FreeExitPanel", Palette.WoodLight, .35f)).GetComponent<Renderer>();
            for (int i = 0; i < 3; i++)
            {
                Box("FreeBlueWindow_" + i, room, new Vector3(5.96f, 2.25f, -.4f + i * 4.7f), new Vector3(.04f, 1.5f, 1.9f), blue);
                var lamp = new GameObject("FreeWarmLamp_" + i, typeof(Light)); lamp.transform.SetParent(room, false);
                lamp.transform.localPosition = new Vector3(-4.9f, 2.8f, -.5f + i * 5.3f);
                Light light = lamp.GetComponent<Light>(); light.type = LightType.Point; light.color = Palette.Accent; light.intensity = 5; light.range = 7;
                Box("FreeLampBulb_" + i, room, lamp.transform.localPosition, Vector3.one * .16f, gold);
            }
            var key = new GameObject("FreeCombatSoftKey", typeof(Light)); key.transform.SetParent(room, false); key.transform.rotation = Quaternion.Euler(42, -28, 0);
            var sun = key.GetComponent<Light>(); sun.type = LightType.Directional; sun.color = Palette.KeyLight; sun.intensity = .9f; sun.shadows = LightShadows.Soft;
            RenderSettings.ambientMode = AmbientMode.Trilight; RenderSettings.ambientSkyColor = Palette.AmbientSky * .55f;
            RenderSettings.ambientEquatorColor = Palette.AmbientEquator * .5f; RenderSettings.ambientGroundColor = Palette.AmbientGround * .6f;
            RenderSettings.fog = true; RenderSettings.fogColor = Palette.Shadow; RenderSettings.fogMode = FogMode.Exponential; RenderSettings.fogDensity = .02f;
            hitRing = MakeRing("FreeImpactRing", room, ringMaterial, .45f, .04f); hitRing.enabled = false;
        }

        Material Mat(string name, Color color, float emission = 0) { var mat = PrimitiveFactory.Material(name, color, emission); materials.Add(mat); return mat; }
        static GameObject Box(string name, Transform parent, Vector3 pos, Vector3 scale, Material mat, bool solid = false) { return PrimitiveFactory.Create(name, PrimitiveType.Cube, parent, pos, scale, mat, solid); }
        internal static CharacterController AddBody(GameObject go, float radius, float height)
        {
            var cc = go.AddComponent<CharacterController>(); cc.radius = radius; cc.height = height; cc.center = Vector3.up * (height * .5f);
            cc.skinWidth = .025f; cc.stepOffset = .12f; cc.slopeLimit = 45; cc.minMoveDistance = 0; return cc;
        }
        internal static void Teleport(CharacterController cc, Vector3 position) { cc.enabled = false; cc.transform.position = position; cc.enabled = true; }
        static Transform FindChild(Transform parent, string name) { foreach (var t in parent.GetComponentsInChildren<Transform>(true)) if (t.name == name) return t; return null; }
        static LineRenderer MakeRing(string name, Transform parent, Material mat, float radius, float width)
        {
            var go = new GameObject(name); go.transform.SetParent(parent, false); var line = go.AddComponent<LineRenderer>();
            line.useWorldSpace = false; line.loop = true; line.positionCount = 48; line.sharedMaterial = mat; line.startWidth = line.endWidth = width;
            for (int i = 0; i < 48; i++) { float a = i * Mathf.PI * 2 / 48; line.SetPosition(i, new Vector3(Mathf.Cos(a) * radius, 0, Mathf.Sin(a) * radius)); }
            return line;
        }
        static AudioClip MakeGrooveTone(bool ready)
        {
            const int rate = 44100;
            float duration = ready ? .23f : .09f;
            var samples = new float[(int)(rate * duration)];
            for (int i = 0; i < samples.Length; i++)
            {
                float t = (float)i / rate;
                float envelope = Mathf.Min(1, t / .004f) * Mathf.Clamp01((duration - t) / .012f) * Mathf.Exp(-t * (ready ? 13 : 32));
                float tone = Mathf.Sin(t * 2 * Mathf.PI * 587.33f);
                if (ready) tone += Mathf.Sin(t * 2 * Mathf.PI * 739.99f) * .4f + Mathf.Sin(t * 2 * Mathf.PI * 880) * .3f;
                samples[i] = tone * envelope * .25f;
            }
            var clip = AudioClip.Create(ready ? "Groove_Ready_Chord" : "Groove_Gain_Tick", samples.Length, 1, rate, false);
            clip.SetData(samples, 0); return clip;
        }

        static AudioClip MakeAccent()
        {
            const int rate = 44100; var samples = new float[(int)(rate * .3f)];
            for (int i = 0; i < samples.Length; i++) { float t = (float)i / rate; samples[i] = (Mathf.Sin(t * 2 * Mathf.PI * 293.665f) + Mathf.Sin(t * 2 * Mathf.PI * 440) * .45f + Mathf.Sin(t * 2 * Mathf.PI * 587.33f) * .25f) * Mathf.Exp(-t * 18) * Mathf.Min(1, t / .004f) * .3f; }
            var clip = AudioClip.Create("FreeFinisher_ClockChord", samples.Length, 1, rate, false); clip.SetData(samples, 0); return clip;
        }
        static Transform FindRigBone(Transform root,params string[] names)
        {
            foreach(var skin in root.GetComponentsInChildren<SkinnedMeshRenderer>(true))
                foreach(var bone in skin.bones)
                {
                    if(bone==null)continue;string key=bone.name;
                    int colon=key.LastIndexOf(':');if(colon>=0)key=key.Substring(colon+1);
                    key=key.Replace("mixamorig","");
                    foreach(string name in names)if(string.Equals(key,name,StringComparison.OrdinalIgnoreCase))return bone;
                }
            return null;
        }

        static AudioClip MakeSwingSound()
        {
            const int rate=44100;var pcm=new float[(int)(rate*.14f)];var random=new System.Random(54);
            for(int i=0;i<pcm.Length;i++){float t=(float)i/rate;float p=t/.14f;pcm[i]=((float)random.NextDouble()*2-1)*Mathf.Sin(p*Mathf.PI)*Mathf.Exp(-p*3)*.13f;}
            var clip=AudioClip.Create("Mallet_ShortAir",pcm.Length,1,rate,false);clip.SetData(pcm,0);return clip;
        }

        static AudioClip MakeHeavyContact()
        {
            const int rate=44100;var pcm=new float[(int)(rate*.25f)];
            for(int i=0;i<pcm.Length;i++){float t=(float)i/rate;pcm[i]=(Mathf.Sin(t*2*Mathf.PI*(72-30*t/.25f))*.6f+Mathf.Sin(t*2*Mathf.PI*293.665f)*.16f)*Mathf.Exp(-t*24)*Mathf.Min(1,t/.003f);}
            var clip=AudioClip.Create("Mallet_HeavyBody",pcm.Length,1,rate,false);clip.SetData(pcm,0);return clip;
        }

        static bool CanReadHardware()
        {
#if UNITY_EDITOR
            var window = UnityEditor.EditorWindow.focusedWindow;
            return window != null && window.GetType().Name == "GameView";
#else
            return Application.isFocused;
#endif
        }
        void OnDestroy()
        {
            DisposeCinematics(); ReleaseMouseCapture();
            encounter?.Dispose();
            if (Clock != null) Clock.Beat -= OnBeat;
            foreach (var mat in materials) if (mat != null) Destroy(mat);
            foreach(var clip in new[]{finisherSound,whooshSound,heavyContactSound,grooveGainSound,grooveReadySound})if(clip!=null)Destroy(clip);
        }
    }
}

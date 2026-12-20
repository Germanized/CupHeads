using System;
using System.IO;
using CupheadOnline;
using CupheadOnline.Net;
using CupheadOnline.Sync;
using UnityEngine;
using Random = System.Random;

static void Check(bool condition, string description)
{
    if (!condition) throw new Exception("FAIL " + description);
    Console.WriteLine("PASS " + description);
}

static T RoundTrip<T>(PacketType type, T packet) where T : struct, IPacket
{
    using var stream = new MemoryStream();
    using var writer = new BinaryWriter(stream);
    NetProtocol.WriteHeader(writer, type, 123);
    packet.Write(writer);
    stream.Position = 0;
    using var reader = new BinaryReader(stream);
    if (reader.ReadByte() != (byte)type || !NetProtocol.AcceptHeader(reader, type, 123))
        throw new Exception("Header mismatch");
    var copy = new T();
    copy.Read(reader);
    if (stream.Position != stream.Length) throw new Exception("Unread data");
    return copy;
}

foreach (var type in new[] { PacketType.DamageEvent, PacketType.ReviveRequest, PacketType.ReviveGrant,
    PacketType.PlayerStatus, PacketType.PlayerState, PacketType.InputFrame, PacketType.SceneReady, PacketType.LevelSync,
    PacketType.EnemyState, PacketType.SceneRequest, PacketType.WeaponEvent, PacketType.StateHash,
    PacketType.DonationResult, PacketType.StatsReport, PacketType.BossState, PacketType.BossHit })
{
    using var stream = new MemoryStream();
    NetProtocol.WriteHeader(new BinaryWriter(stream), type, 321);
    stream.Position = 1;
    Check(!NetProtocol.AcceptHeader(new BinaryReader(stream), type, 322), "retry rejects old " + type);
}
Check(NetTick.IsNewer(0, uint.MaxValue) && !NetTick.IsNewer(99, 99), "sequence wrap and duplicate");
var peer = new HostHandshake();
Check(!peer.Transition(HostPeerStage.Connected) && peer.CanBegin, "lobby membership alone cannot complete handshake");
Check(peer.Transition(HostPeerStage.WaitingHello) && peer.Transition(HostPeerStage.WaitingReady)
    && !peer.Transition(HostPeerStage.WaitingHello), "late transport callback cannot undo welcome");
Check(peer.Transition(HostPeerStage.Connected) && !peer.Transition(HostPeerStage.WaitingReady)
    && !peer.CanBegin && peer.Stage == HostPeerStage.Connected, "connected peer cannot fall back to waiting on refresh or duplicate hello");
Check(peer.Transition(HostPeerStage.Lobby) && peer.Transition(HostPeerStage.WaitingReady)
    && peer.Transition(HostPeerStage.Connected), "rejoining peer can send hello before transport callback");
foreach (var type in new[] { PacketType.LobbySync, PacketType.SaveProfile, PacketType.SceneReady, PacketType.SessionSignal,
    PacketType.InputFrame, PacketType.StatsReport, PacketType.SceneRequest })
    Check(!NetProtocol.AcceptGuestPacket(type, false) && NetProtocol.AcceptGuestPacket(type, true),
        "only the primary guest can send " + type);
Check(!NetProtocol.AcceptGuestPacket(PacketType.SessionStart, true)
    && !NetProtocol.AcceptGuestPacket(PacketType.ReviveGrant, true)
    && !NetProtocol.AcceptGuestPacket(PacketType.LevelSync, true), "host-only decisions stay on host");
var signal = RoundTrip(PacketType.SessionSignal, new SessionSignalPacket { Signal = (byte)SessionSignalKind.PauseOn, SceneSeed = 111 });
Check(signal.AppliesTo(111) && !signal.AppliesTo(123), "late pause cannot freeze a retry");
signal.Signal = (byte)SessionSignalKind.RequestRecovery;
Check(signal.AppliesTo(123), "resync works even when seeds disagree");
var chunk = new SaveMirrorChunkPacket { TransferId = 1, Slot = 1, ChunkIndex = 1, ChunkCount = 2,
    TotalBytes = SaveMirrorChunkPacket.MaxChunkBytes + 3, Data = new byte[3] };
Check(RoundTrip(PacketType.SaveMirrorChunk, chunk).HasValidLayout(50000, 10), "save tail has exact size");
chunk.TotalBytes++;
Check(!chunk.HasValidLayout(50000, 10), "short save tail cannot be zero padded");
chunk.ChunkIndex = 0;
Check(!chunk.HasValidLayout(50000, 10), "short interior save chunk rejected");
RemoteInputDriver.Apply(new InputFramePacket { Tick = 7 });
RemoteInputDriver.Apply(new InputFramePacket { Tick = 9, PressCounters = 1 });
RemoteInputDriver.Apply(new InputFramePacket { Tick = 8, Buttons = 1 });
Check(RemoteInputDriver.WasPressedThisFrame(1, CupheadButton.Jump)
    && !RemoteInputDriver.IsPressed(1, CupheadButton.Jump), "lost tap recovered, old input ignored");
Time.frameCount++;
Check(!RemoteInputDriver.WasPressedThisFrame(1, CupheadButton.Jump), "tap not repeated");
Time.realtimeSinceStartup = 1;
Check(!RemoteInputDriver.HasDataFor(PlayerId.PlayerTwo), "stalled controls go neutral");

RemoteInputDriver.Apply(new InputFramePacket { Tick = 80, PressCounters = 2 });
Check(!RemoteInputDriver.WasPressedThisFrame(1, CupheadButton.Jump), "no phantom tap after a long stall");

var host = new LevelPlayerController { id = PlayerId.PlayerOne };
var guest = new PlanePlayerController { id = PlayerId.PlayerTwo };
PlayerManager.Players = new AbstractPlayerController[] { host, guest };
DamageAuthority.ApplyAuthorized(new DamageEventPacket { TargetPlayerId = 1, Damage = 1, Tick = 60, StoneTime = -1 });
DamageAuthority.ApplyAuthorized(new DamageEventPacket { TargetPlayerId = 1, Damage = 1, Tick = 61, StoneTime = -2 });
DamageAuthority.ApplyAuthorized(new DamageEventPacket { TargetPlayerId = 1, Damage = 1, Tick = 59 });
Check(guest.damageReceiver.Hits == 1, "plane hit and stale damage rejection");

var status = new PlayerStatusPacket { ParticipantId = 1, Sequence = 3, Tick = 50,
    Health = 1, HealthMax = 3, Flags = 16, SuperMeter = 42, PosX = 175 };
Check(ParticipantStatusTracker.Receive(RoundTrip(PacketType.PlayerStatus, status)) && guest.stats.Health == 1
    && guest.stats.SuperMeter == 42, "missed hit and meter repaired");
status.Sequence = 2;
status.Health = 3;
Check(!ParticipantStatusTracker.Receive(status) && guest.stats.Health == 1, "stale heal ignored");
status.Sequence = 4;
status.Flags = 17;
status.Health = 0;
Check(ParticipantStatusTracker.Receive(status) && guest.stats.Deaths == 1, "missed death creates native event");
Check(!ParticipantStatusTracker.Receive(status) && guest.stats.Deaths == 1, "duplicate death ignored");
status.Sequence++;
ParticipantStatusTracker.Receive(status);
Check(guest.stats.Deaths == 1, "dead heartbeat does not repeat death");
var request = new ReviveRequestPacket { Tick = 71, TargetParticipantId = 1 };
ParticipantReviveController.ResolveHostReviveRequest(1, RoundTrip(PacketType.ReviveRequest, request), Plugin.Net);
ParticipantReviveController.ResolveHostReviveRequest(1, request, Plugin.Net);
request.Tick++;
ParticipantReviveController.ResolveHostReviveRequest(1, request, Plugin.Net);
Check(host.stats.Health == 2 && Plugin.Net.Grants.Count == 1, "repeated heart request costs exactly one HP");
status.Sequence++;
status.Flags = 16;
status.Health = 1;
Check(ParticipantStatusTracker.Receive(status) && guest.Revives == 1
    && guest.transform.position.x == 175, "remote body revives at owner position");
status.Sequence++;
status.SuperMeter = float.NaN;
Check(!ParticipantStatusTracker.Receive(status), "non-finite status ignored");
status.SuperMeter = 0;
status.ParticipantId = 0;
Check(!ParticipantStatusTracker.Receive(status) && host.stats.Health == 2, "owner immune to peer status");
MultiplayerSession.IsHost = false;
guest.stats.SetHP(0);
var grant = RoundTrip(PacketType.ReviveGrant, Plugin.Net.Grants[0]);
ParticipantReviveController.ApplyGrant(grant);
ParticipantReviveController.ApplyGrant(grant);
Check(guest.Revives == 2 && guest.stats.Health == 1, "duplicate grant revives once");
var ghost = new PlayerDeathEffect { playerId = PlayerId.PlayerOne };
Check(ParticipantReviveController.TryOverrideReviveOutOfFrame(ghost)
      && Plugin.Net.Requests.Count == 0, "proxy cannot spend a heart");
ParticipantReviveController.ReportParry(ghost);
Check(Plugin.Net.Requests.Count == 1 && Plugin.Net.Requests[0].IsParry
    && Plugin.Net.Requests[0].TargetParticipantId == 0, "parry identifies the touched ghost");
MultiplayerSession.End();
Plugin.LatencyFriendlyDamage = false;
status.ParticipantId = 1;
status.Health = 2;
Check(ParticipantStatusTracker.Receive(status) && guest.stats.Health == 2, "strict-mode guest follows host HP");
SceneLoader.CurrentlyLoading = true;
status.Sequence++;
Check(!ParticipantStatusTracker.Receive(status), "loading scene rejects damage correction");

SceneLoader.CurrentlyLoading = false;
LevelOutcomeSync.OnSceneChanged();
Check(!LevelOutcomeSync.AllowLoss(Level.Current), "guest cannot independently end the battle");
Check(!LevelOutcomeSync.AllowWin(Level.Current), "guest knockout waits for host");
Time.unscaledTime = 13;
LevelOutcomeSync.Update();
Check(!Level.Won && SessionSync.Recoveries == 1, "delayed result requests recovery without awarding a win");
LevelOutcomeSync.OnHostLevelLost(7);
Check(!Level.Current.Ending, "wrong battle loss ignored");
LevelOutcomeSync.OnHostLevelLost(6);
LevelOutcomeSync.OnHostLevelLost(6);
Check(Level.Current.Losses == 1 && !LevelOutcomeSync.IsLocalWinParked, "confirmed loss overrides pending win once");
Level.Current = new Level();
LevelOutcomeSync.OnSceneChanged();
MultiplayerSession.IsHost = true;
Check(LevelOutcomeSync.AllowLoss(Level.Current) && Plugin.Net.Outcomes.Count == 1
    && Plugin.Net.Outcomes[0].SyncKind == LevelSyncKind.Lost, "host announces loss");
LevelOutcomeSync.ResendOutcome();
Check(Plugin.Net.Outcomes.Count == 2, "recovery includes outcome");
LevelOutcomeSync.OnSceneChanged();
LevelOutcomeSync.ResendOutcome();
Check(Plugin.Net.Outcomes.Count == 2, "retry clears previous outcome");

MultiplayerSession.IsHost = false;
SceneLoader.CurrentlyLoading = true;
LevelOutcomeSync.OnHostLevelLost(6);
Check(!Level.Current.Ending, "recovery does not end an unloading level");
SceneLoader.CurrentlyLoading = false;
LevelOutcomeSync.Update();
Check(Level.Current.Losses == 1, "recovery applies the confirmed result after loading");

MultiplayerSession.End();
Level.Current = new Level();
SceneLoader.CurrentlyLoading = true;
int loaded = 0;
SceneInbox.Receive(() => loaded = 1);
SceneInbox.Receive(() => loaded = 2);
SceneInbox.Update();
Check(loaded == 0 && SceneInbox.HasPending, "overlapping requests do not change an unloading scene");
SceneLoader.CurrentlyLoading = false;
SceneInbox.Update();
SceneInbox.Update();
Check(loaded == 2 && !SceneInbox.HasPending, "fast retries follow the latest host destination once");
SceneLoader.CurrentlyLoading = true;
SceneInbox.Receive(() => loaded = 3);
MultiplayerSession.End();
SceneLoader.CurrentlyLoading = false;
SceneInbox.Update();
Check(loaded == 2, "session teardown cancels pending level");

MultiplayerSession.IsHost = true;
Plugin.Net.Outcomes.Clear();
LevelReadyGate.OnSceneLoadStarted();
LevelReadyGate.OnGuestSceneReady(new SceneReadyPacket { LevelEnum = 6 });
Check(Plugin.Net.Outcomes.Count == 0, "old copy of the same level cannot release the guest");
LevelReadyGate.OnLevelStarted();
Check(Plugin.Net.Outcomes.Count == 1 && !LevelReadyGate.IsHolding, "early ready releases when the new level starts");
LevelReadyGate.OnSceneLoadStarted();
LevelReadyGate.OnLevelStarted();
PauseSync.OnRemotePause(true);
Check(LevelReadyGate.IsHolding && !PauseSync.IsFrozenForPartner, "ready gate owns initial pause");
LevelReadyGate.OnGuestSceneReady(new SceneReadyPacket { LevelEnum = 6 });
PauseSync.Update();
Check(!LevelReadyGate.IsHolding && PauseSync.IsFrozenForPartner && PauseManager.state == PauseManager.State.Paused,
    "partner pause survives ready gate release");
PauseSync.OnRemotePause(false);
Check(PauseManager.state == PauseManager.State.Running, "partner resume releases pause");
var menu = new LevelPauseGUI();
PauseManager.Pause();
PauseSync.OnLocalPauseMenuOpened(menu);
PauseSync.OnRemotePause(true);
Check(!PauseSync.OnLocalPauseMenuClosing(menu), "overlapping pauses wait for the other menu");
MultiplayerSession.End();
Check(PauseManager.state == PauseManager.State.Running, "disconnect releases partner freeze");

LevelReadyGate.OnSceneLoadStarted();
LevelReadyGate.OnLevelStarted();
Time.unscaledTime += 11;
LevelReadyGate.Update();
Check(!LevelReadyGate.IsHolding && Plugin.Net.Outcomes[^1].SyncKind == LevelSyncKind.Go
    && Plugin.Net.Outcomes[^1].LevelEnum == 6, "ready timeout releases the actual level before clearing its number");

Plugin.Net.Outcomes.Clear();
Level.Current.Ending = true;
LevelOutcomeSync.ResendOutcome();
Check(Plugin.Net.Outcomes.Count == 1 && Plugin.Net.Outcomes[0].SyncKind == LevelSyncKind.Lost,
    "rejoin on defeat screen restores host result");
MultiplayerSession.End();
Level.Won = true;
LevelOutcomeSync.ResendOutcome();
Check(Plugin.Net.Outcomes.Count == 2 && Plugin.Net.Outcomes[1].SyncKind == LevelSyncKind.Won,
    "rejoin on victory screen restores host result");
MultiplayerSession.End();
MultiplayerSession.IsHost = false;
Level.Won = false;
Level.Current = new Level();
SceneLoader.CurrentlyLoading = true;
LevelOutcomeSync.OnHostLevelWon(6);
Time.unscaledTime += 6;
LevelOutcomeSync.Update();
Check(!Level.Won, "queued victory cannot end the unloading level");
SceneLoader.CurrentlyLoading = false;
LevelOutcomeSync.Update();
LevelOutcomeSync.OnHostLevelLost(6);
Check(!Level.Won && !Level.Current.Ending, "victory timer starts on load and rejects conflicting loss");
Time.unscaledTime += 5;
LevelOutcomeSync.Update();
Check(Level.Won, "queued victory completes after loading");

MultiplayerSession.End();
Level.Current = new Level();
Level.Won = false;
Plugin.LatencyFriendlyDamage = true;
MultiplayerSession.IsHost = true;
Plugin.Net.Grants.Clear();
host.stats.SetHP(0);
guest.stats.SetHP(2);
request = new ReviveRequestPacket { Tick = 200, TargetParticipantId = 0 };
ParticipantReviveController.ResolveHostReviveRequest(0, request, Plugin.Net);
Check(host.IsDead && Plugin.Net.Grants.Count == 1 && Plugin.Net.Grants[0].ApplyDonorCost,
    "host ghost waits for donor confirmation");
var payment = new DonationResultPacket { Target = 0, RequestTick = 200, Paid = true };
ParticipantReviveController.OnDonationResult(2, payment, Plugin.Net);
Check(host.IsDead, "wrong participant cannot confirm a donation");
MultiplayerSession.IsHost = false;
guest.stats.SetHP(1);
ParticipantReviveController.ApplyGrant(Plugin.Net.Grants[0]);
Check(!Plugin.Net.Receipts[0].Paid && guest.stats.Health == 1, "intervening hit protects donor's last HP");
MultiplayerSession.IsHost = true;
ParticipantReviveController.OnDonationResult(1, Plugin.Net.Receipts[0], Plugin.Net);
Check(host.IsDead, "rejected donation cannot create a free revive");
guest.stats.SetHP(2);
request.Tick++;
ParticipantReviveController.ResolveHostReviveRequest(0, request, Plugin.Net);
ParticipantReviveController.OnDonationResult(1, payment, Plugin.Net);
Check(host.IsDead && Plugin.Net.Grants.Count == 2, "old receipt cannot approve a new request");
MultiplayerSession.IsHost = false;
ParticipantReviveController.ApplyGrant(Plugin.Net.Grants[1]);
ParticipantReviveController.ApplyGrant(Plugin.Net.Grants[1]);
Check(Plugin.Net.Receipts.Count == 2 && Plugin.Net.Receipts[1].Paid && guest.stats.Health == 1,
    "duplicate debit spends one heart");
MultiplayerSession.IsHost = true;
payment = RoundTrip(PacketType.DonationResult, Plugin.Net.Receipts[1]);
ParticipantReviveController.OnDonationResult(1, payment, Plugin.Net);
ParticipantReviveController.OnDonationResult(1, payment, Plugin.Net);
Check(host.Revives == 1 && host.stats.Health == 1, "confirmed donation revives once");
host.stats.SetHP(3);
guest.stats.SetHP(0);
Plugin.Net.CanSendGrant = false;
request.Tick++;
ParticipantReviveController.ResolveHostReviveRequest(1, request, Plugin.Net);
Check(host.stats.Health == 3, "failed grant does not charge a local donor");

// Exercise the real chunk assembly, compression and restore code with a
// disposable in-memory guest profile. No Steam folder or save path is used.
MultiplayerSession.End();
MultiplayerSession.IsHost = false;
Dialoguer.State = "guest";
PlayerData.CurrentSaveFileIndex = 0;
PlayerData._saveFiles[0] = new PlayerData { progress = "guest 0" };
PlayerData._saveFiles[1] = new PlayerData { progress = "guest 1" };
PlayerData._saveFiles[1].Loadouts.primaryWeapon = 19;
Check(SaveMirror.BlockLocalDiskSaves && !SaveMirror.EnsureGuestSnapshot(), "block guest writes before save initialization");
PlayerData.Initialized = true;
MultiplayerSession.Start();
var original = new PlayerData { progress = "host", dialoguerState = "host dialogue" };
var random = new byte[14500];
new Random(97).NextBytes(random);
original.progress += Convert.ToBase64String(random);
using var packed = new MemoryStream();
using (var gzip = new System.IO.Compression.GZipStream(packed, System.IO.Compression.CompressionMode.Compress, true))
    gzip.Write(System.Text.Encoding.UTF8.GetBytes(JsonUtility.ToJson(original)));
var compressed = packed.ToArray();
SaveMirrorChunkPacket Part(int index, ushort transfer = 65535, byte slot = 1)
{
    int split = SaveMirrorChunkPacket.MaxChunkBytes;
    return new SaveMirrorChunkPacket { ChunkIndex = (ushort)index, Slot = slot, TransferId = transfer,
        ChunkCount = 2, TotalBytes = compressed.Length, Data = index == 0 ? compressed[..split] : compressed[split..] };
}
ShopScene.Current = new ShopScene();
SaveMirror.OnChunkReceived(Part(1));
SaveMirror.OnChunkReceived(Part(0, slot: 0));
SaveMirror.OnChunkReceived(Part(1));
Check(SaveMirror.MirrorsApplied == 0, "mixed slots and duplicate chunks do not complete a transfer");
SaveMirror.OnChunkReceived(Part(0));
SaveMirror.Update();
Check(Dialoguer.State == "guest" && PlayerData.CurrentSaveFileIndex == 0, "defer both save and dialogue during shop");
ShopScene.Current = null;
SaveMirror.Update();
Check(SaveMirror.MirrorsApplied == 1 && PlayerData.GetDataForSlot(1).progress == original.progress
    && PlayerData.GetDataForSlot(1).Loadouts.primaryWeapon == 19 && Dialoguer.State == "host dialogue",
    "out-of-order save applies once and keeps guest equipment");
SaveMirror.OnChunkReceived(Part(0, 1));
SaveMirror.OnChunkReceived(Part(1));
SaveMirror.OnChunkReceived(Part(1, 1));
SaveMirror.OnChunkReceived(Part(0, 1));
SaveMirror.OnChunkReceived(Part(1, 1));
Check(SaveMirror.MirrorsApplied == 2, "save transfer IDs wrap and late copies cannot overwrite a newer one");
PlayerData._saveFiles[2] = new PlayerData();
MultiplayerSession.End();
Check(PlayerData.CurrentSaveFileIndex == 0 && PlayerData.GetDataForSlot(1).progress == "guest 1"
    && PlayerData.GetDataForSlot(2) == null && Dialoguer.State == "guest", "disconnect restores original slots, selection and dialogue");

Check(NetProtocol.LiveFrame(PacketType.InputFrame) && NetProtocol.LiveFrame(PacketType.PlayerState)
    && !NetProtocol.LiveFrame(PacketType.SceneReady) && !NetProtocol.LiveFrame(PacketType.LevelSync)
    && !NetProtocol.LiveFrame(PacketType.StatsReport), "loading filters gameplay but preserves startup and outcome messages");
bool BadPacket<T>(PacketType type, T packet) where T : struct, IPacket
{
    try { RoundTrip(type, packet); return false; }
    catch (IOException) { return true; }
}
Check(BadPacket(PacketType.EnemyState, new EnemyStatePacket { AnimTime = float.NaN })
    && BadPacket(PacketType.StateHash, new StateHashPacket { P1X = float.PositiveInfinity }),
    "invalid enemy and recovery numbers rejected before simulation");
var battle = new TestBattle();
Level.Current = battle;
var sample = new StateHashPacket { Flags = 3, Tick = 12, BossHp = 901, P1X = 1500 };
SessionSync.Recoveries = 0;
DesyncSentinel.OnHostSample(sample);
DesyncSentinel.OnHostSample(sample);
sample.Tick = 11;
DesyncSentinel.OnHostSample(sample);
Check(SessionSync.Recoveries == 0, "reordered and duplicate samples do not count as repeated divergence");
sample.Tick = 13;
DesyncSentinel.OnHostSample(sample);
Check(SessionSync.Recoveries == 1 && battle.properties.CurrentHealth == 900, "position-only divergence leaves boss HP alone");
DesyncSentinel.Reset();
sample.Tick = 14;
sample.BossHp = 500;
DesyncSentinel.OnHostSample(sample);
DesyncSentinel.Reset();
sample.Tick++;
DesyncSentinel.OnHostSample(sample);
Check(SessionSync.Recoveries == 1, "retry clears old mismatch streak");
sample.Tick++;
DesyncSentinel.OnHostSample(sample);
Check(SessionSync.Recoveries == 2 && battle.properties.CurrentHealth == 900,
    "boss divergence requests one ordered recovery without applying an old health sample");

// Exercise the production sender, codecs, receiver registry, hit replay and
// corrections together. Every replay below goes through the same prefix gate.
Check(!NetProtocol.AcceptGuestPacket(PacketType.BossHit, true)
    && !NetProtocol.AcceptGuestPacket(PacketType.BossState, true)
    && !NetProtocol.AcceptGuestPacket(PacketType.BossHit, false), "only host can announce boss damage and phase");
Check(BadPacket(PacketType.BossHit, new BossHitPacket { Damage = 1, NameId = 1, InstanceId = 2, Source = 6 })
    && BadPacket(PacketType.BossState, new BossStatePacket { Total = 12, Hp = 4, Patterns = [1], PatternIndex = 1 })
    && BadPacket(PacketType.BossState, new BossStatePacket { Total = 12, Hp = 13 })
    && BadPacket(PacketType.BossState, new BossStatePacket { Total = 1, NextPatterns = new int[129] })
    && BadPacket(PacketType.EnemyState, new EnemyStatePacket { AnimTime = 1.01f }),
    "bad hit source, attack cursor, health, oversized order and clip position rejected");

MultiplayerSession.IsHost = true;
EnemySyncManager.Reset();
Time.unscaledTime = 200;
var hostBoss = new DamageReceiver();
hostBoss.OnDamageTaken += battle.properties.Hit;
hostBoss.Animator.State.normalizedTime = 0.62f;
UnityEngine.Object.Targets = [hostBoss];
battle.properties.State(0).Advance();
battle.properties.State(1).patterns = [Attack.Volley, Attack.Jump];
battle.properties.State(1).Advance();
EnemySyncManager.Tick();
var initial = RoundTrip(PacketType.BossState, Plugin.Net.Bosses[0]);
var clip = RoundTrip(PacketType.EnemyState, Plugin.Net.Enemies[0]);
Check(initial.Phase == 0 && initial.PatternIndex == 1 && initial.NextIndex == 1
    && initial.NextPatterns.Length == 2 && battle.properties.State(0).Cursor == 1,
    "host reads both attack lists without consuming an attack");
Check(clip.AnimTime == 0.62f && clip.AnimHash == 11, "clip progress travels with animator state");
var shot = new DamageDealer.DamageInfo(225, DamageDealer.Direction.Left, new Vector2(2, 10), DamageDealer.DamageSource.Super);
hostBoss.TakeDamage(shot);
hostBoss.TakeDamage(shot);
Time.unscaledTime += 0.1f;
EnemySyncManager.Tick();
var boundary = RoundTrip(PacketType.BossState, Plugin.Net.Bosses[1]);
var hitA = RoundTrip(PacketType.BossHit, Plugin.Net.Hits[0]);
var hitB = RoundTrip(PacketType.BossHit, Plugin.Net.Hits[1]);
Check(hitA.Sequence != hitB.Sequence && hitB.Sequence < boundary.Sequence
    && boundary.Hp == 450 && boundary.Phase == 0 && hitA.StoneTime == -1f
    && hitA.OriginY == 10 && hitA.Direction == 1 && hitA.Source == 4,
    "two hits on one tick retain order and native hit data at the exact phase threshold");
hostBoss.TakeDamage(shot);
Time.unscaledTime += 0.1f;
EnemySyncManager.Tick();
var crossed = RoundTrip(PacketType.BossState, Plugin.Net.Bosses[2]);
Check(crossed.Phase == 1 && crossed.Hp == 225, "host reports the actual changed phase");
EnemySyncManager.Reset();
MultiplayerSession.IsHost = false;
var clientBattle = new TestBattle();
Level.Current = clientBattle;
var clientBoss = new DamageReceiver();
clientBoss.gameObject.transform.Sibling = 3;
clientBoss.OnDamageTaken += clientBattle.properties.Hit;
UnityEngine.Object.Targets = [];
clientBoss.TakeDamage(shot);
Check(clientBattle.properties.CurrentHealth == 900, "guest collision cannot predict a boss kill or double damage");
SceneLoader.CurrentlyLoading = true;
BossCombat.Receive(initial);
BossCombat.Receive(hitA);
BossCombat.Receive(hitB);
BossCombat.Receive(hitB);
BossCombat.Receive(boundary);
SceneLoader.CurrentlyLoading = false;
EnemySyncManager.Tick();
Check(clientBattle.properties.State(0).Cursor == 1 && clientBattle.properties.State(1).Cursor == 1
    && clientBattle.properties.State(1).patterns[0] == Attack.Volley && clientBattle.properties.CurrentHealth == 900,
    "guest installs both attack orders while late spawn blocks dependent health checkpoint");
UnityEngine.Object.Targets = [clientBoss];
Time.unscaledTime += 0.51f;
EnemySyncManager.Tick();
Check(BossCombat.Replayed == 2 && clientBattle.properties.CurrentHealth == 450 && clientBattle.properties.Phase == 0
    && clientBattle.timeline.Taken == 450, "late target resolves across differing sibling indices, duplicate hit ignored");
BossCombat.Receive(crossed);
BossCombat.Receive(hitA);
BossCombat.Receive(boundary);
Check(clientBattle.properties.CurrentHealth == 225 && clientBattle.properties.Phase == 1
    && clientBattle.properties.Changes == 1 && clientBattle.timeline.Taken == 675,
    "missing hit repaired through native phase callback once, stale health and hits cannot rewind");
var endState = crossed;
endState.Sequence++;
endState.Hp = 0;
BossCombat.Receive(endState);
BossCombat.Receive(endState);
Check(clientBattle.properties.Knockouts == 1, "checkpoint knockout delivered once");

var fresh = new TestBattle();
Level.Current = fresh;
EnemySyncManager.Reset();
var scaled = initial;
scaled.Total = scaled.Hp = 1800;
scaled.TimelineTotal = 1800;
BossCombat.Receive(scaled);
Check(fresh.properties.CurrentHealth == 1800 && fresh.properties.TotalHealth == 1800 && fresh.timeline.Taken == 0
    && EnemySyncManager.HostTimelineTotal == 1800 && EnemySyncManager.DisplayMultiplier == 2f,
    "retry resets ordering and applies host scaling without fake damage");
fresh.properties.CurrentHealth = 500;
var equal = crossed;
equal.Total = 1800;
equal.Hp = 500;
equal.TimelineDamage = 0;
BossCombat.Receive(equal);
Check(fresh.properties.Phase == 1 && fresh.properties.Changes == 1 && fresh.timeline.Taken == 0,
    "equal HP still runs a missing native phase change");
equal.Sequence++;
equal.TimelineDamage = 1365;
BossCombat.Receive(equal);
Check(fresh.timeline.Taken == 1365 && fresh.properties.CurrentHealth == 500 && fresh.properties.Changes == 1,
    "scripted phase progress updates the death card without another boss hit");
var order = new BossPatterns(fresh.properties.State(1));
int[] values = order.Read(out int previous);
order.Align(values, previous, 1);
order.Align(values, 0, 2);
Check(fresh.properties.State(1).Cursor == previous && previous == 1, "one delayed attack does not skip the next selection");
order.Align(values, 0, 2.5f);
order.Align([9999], 0, 3);
Check(fresh.properties.State(1).Cursor == 0 && fresh.properties.State(1).patterns.Length == 2,
    "persistent attack drift repaired, undefined enum cannot replace the order");

EnemySyncManager.Reset();
var actor = new SeparateTarget();
actor.OnDamageTakenEvent += Level.Current.timeline.DealDamage;
var root = new DamageReceiver();
root.gameObject.transform.name = "Potato";
root.OnDamageTaken += actor.Hit;
UnityEngine.Object.Targets = [root];
MultiplayerSession.IsHost = true;
EnemySyncManager.Tick();
var targetHp = RoundTrip(PacketType.BossHit, Plugin.Net.Hits[^1]);
Check(targetHp.Damage == 0 && targetHp.TargetHp == 100, "host finds a damage subscriber's separate health");
MultiplayerSession.IsHost = false;
EnemySyncManager.Reset();
targetHp.TargetHp = 38;
BossCombat.Receive(targetHp);
targetHp.Sequence++;
BossCombat.Receive(targetHp);
Check(actor.Health == 38 && BossCombat.Replayed == 1, "target checkpoint only deals the missing hit amount");
targetHp.Sequence++;
targetHp.TargetHp = 0;
BossCombat.Receive(targetHp);
Check(actor.Health == 0 && actor.Deaths == 1, "individual target can finish through its native damage handler");
Check(!EnemyRegistry.TryGet(123, targetHp.NameId, false, out _), "host ambiguity disables guest name fallback");
var twin = new DamageReceiver();
twin.gameObject.transform.name = "Potato";
twin.gameObject.transform.Sibling = 1;
UnityEngine.Object.Targets = [root, twin];
EnemyRegistry.Clear();
Check(!EnemyRegistry.TryGet(123, targetHp.NameId, true, out _), "ambiguous name fallback cannot damage a different twin");
BossCombat.Receive(new BossHitPacket { Sequence = 90, Level = 6, InstanceId = 123, NameId = targetHp.NameId, Damage = 1 });
Time.unscaledTime += 1;
BossCombat.Drain();
Check(BossCombat.Missed == 1 && actor.Deaths == 1, "unresolved target expires without blocking future checkpoints");

EnemySyncManager.Reset();
MultiplayerSession.IsHost = true;
var departed = new SeparateTarget();
departed.OnDamageTakenEvent += Level.Current.timeline.DealDamage;
var stage = new DamageReceiver();
stage.OnDamageTaken += departed.Hit;
UnityEngine.Object.Targets = [stage];
EnemySyncManager.Tick();
stage.TakeDamage(shot);
stage.gameObject.activeInHierarchy = false;
UnityEngine.Object.Targets = [];
Time.unscaledTime += 0.6f;
EnemySyncManager.Tick();
var finish = Plugin.Net.Hits[^1];
Check(finish.Damage == 0 && finish.TargetHp == 0, "stage completion survives target despawn between scans");
EnemySyncManager.TriggerRecoveryBurst();
Time.unscaledTime += 0.1f;
EnemySyncManager.Tick();
var again = Plugin.Net.Hits[^1];
Check(again.Sequence > finish.Sequence && again.InstanceId == finish.InstanceId && again.TargetHp == 0,
    "recovery repeats a finished stage after the actor has disappeared");
EnemySyncManager.Reset();
MultiplayerSession.IsHost = false;
var lateStage = new DamageReceiver();
var lateActor = new SeparateTarget();
lateActor.OnDamageTakenEvent += Level.Current.timeline.DealDamage;
lateStage.OnDamageTaken += lateActor.Hit;
UnityEngine.Object.Targets = [lateStage];
BossCombat.Receive(again);
Check(lateActor.Deaths == 1, "rejoining guest can complete an earlier stage through its own native hit");
EnemySyncManager.Reset();
Time.unscaledTime += 1;
var ordinary = new DamageReceiver();
var add = new SeparateTarget();
ordinary.OnDamageTaken += add.Hit;
UnityEngine.Object.Targets = [ordinary];
BossCombat.Receive(again);
Check(add.Health == 100, "a completion marker cannot kill a disposable add without a timeline listener");

var a = new Animator();
var animation = new EnemyStatePacket { AnimHash = 93, AnimTime = 0.55f };
EnemyAnimation.Apply(animation, a, false);
Time.unscaledTime += 0.22f;
EnemyAnimation.Apply(animation, a, false);
Check(a.Plays == 1 && a.State.normalizedTime == 0.55f, "persistent state mismatch adopts the host's playback position");
animation.AnimTime = 0.85f;
EnemyAnimation.Apply(animation, a, false);
Check(a.speed > 1 && a.speed <= 1.16f && a.Plays == 1, "same clip drift corrects without replaying animation events");
EnemyAnimation.Apply(animation, a, true);
Check(a.speed == 1, "hit pause removes playback adjustment");
animation.AnimTime = 0.1f;
EnemyAnimation.Apply(animation, a, false);
Check(a.speed < 1 && a.Plays == 1 && Math.Abs(EnemyAnimation.Drift(0.02f, 0.98f, true) - 0.04f) < 0.001f,
    "guest lead slows down and loop wrap takes the short path");
a.speed = 0;
Time.unscaledTime += 1;
EnemyAnimation.Tick();
Check(a.speed == 0, "correction expiry respects a scripted pause");
a.speed = 1;
EnemyAnimation.Apply(animation, a, false);
MultiplayerSession.End();
Check(a.speed == 1 && BossCombat.Missed == 0, "disconnect restores animator speed and clears pending combat");

int DrawAttack(int slot)
{
    var roll = CupheadOnline.Patches.BossRollPatch.Enter(slot);
    try { return UnityEngine.Random.Draw(); }
    finally { CupheadOnline.Patches.BossRollPatch.Finalizer(roll); }
}
UnityEngine.Random.InitState(100);
int firstAttack = DrawAttack(1);
int otherAttack = DrawAttack(2);
int secondAttack = DrawAttack(1);
Check(firstAttack != otherAttack && firstAttack != secondAttack && UnityEngine.Random.Draw() == 100,
    "custom attack routines keep separate rolls and restore ambient randomness on yield");
EnemySyncManager.Reset();
UnityEngine.Random.InitState(501);
Check(firstAttack == DrawAttack(1) && secondAttack == DrawAttack(1) && UnityEngine.Random.Draw() == 501,
    "same scene seed replays custom attacks despite unrelated random draws");

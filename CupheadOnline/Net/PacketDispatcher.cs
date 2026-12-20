using System.IO;
using CupheadOnline.Patches;
using CupheadOnline.Sync;
using CupheadOnline.UI;

namespace CupheadOnline.Net
{
    /// <summary>
    /// Routes incoming packets (already on the main thread, called from
    /// SteamNetManager.Poll) to the appropriate handler. Any exception a handler
    /// throws is contained per packet by SteamNetManager.
    /// </summary>
    public static class PacketDispatcher
    {
        public static void Dispatch(PacketType type, BinaryReader r, byte sourceParticipantId)
        {
            switch (type)
            {
                // ── Per-frame unreliable ──────────────────────────────────────
                case PacketType.PlayerState:
                {
                    var pkt = new PlayerStatePacket();
                    pkt.Read(r);
                    RemotePlayer.OnStateReceived(pkt);
                    break;
                }

                case PacketType.InputFrame:
                {
                    if (!MultiplayerSession.IsActive) break;
                    var pkt = new InputFramePacket();
                    pkt.Read(r);
                    byte participantId = sourceParticipantId == byte.MaxValue
                        ? (byte)MultiplayerSession.GetPrimaryRemoteGameplayId()
                        : sourceParticipantId;

                    if (participantId <= (byte)PlayerId.PlayerTwo
                     && !MultiplayerSession.IsNetworkControlledParticipant(participantId))
                        break;

                    RemoteInputDriver.Apply(participantId, pkt);
                    break;
                }

                case PacketType.EnemyState:
                {
                    // Only the CLIENT receives enemy states from the host
                    if (MultiplayerSession.IsHost) break;
                    var pkt = new EnemyStatePacket();
                    pkt.Read(r);
                    EnemySyncManager.OnEnemyStateReceived(pkt);
                    break;
                }

                // ── Reliable events ───────────────────────────────────────────
                case PacketType.BossState:
                {
                    if (!MultiplayerSession.IsClient) break;
                    var pkt = new BossStatePacket();
                    pkt.Read(r);
                    BossCombat.Receive(pkt);
                    break;
                }
                case PacketType.BossHit:
                {
                    if (!MultiplayerSession.IsClient) break;
                    var pkt = new BossHitPacket();
                    pkt.Read(r);
                    BossCombat.Receive(pkt);
                    break;
                }
                case PacketType.WeaponEvent:
                {
                    var pkt = new WeaponEventPacket();
                    pkt.Read(r);
                    RemoteWeaponReplicator.Apply(pkt);
                    break;
                }

                case PacketType.DamageEvent:
                {
                    var pkt = new DamageEventPacket();
                    pkt.Read(r);

                    if (MultiplayerSession.IsHost)
                    {
                        if (!Plugin.LatencyFriendlyDamage)
                            break;
                        if (!MultiplayerSession.IsNetworkControlledParticipant(pkt.TargetPlayerId))
                            break;
                        if (sourceParticipantId != byte.MaxValue && sourceParticipantId != pkt.TargetPlayerId)
                            break;

                        DamageAuthority.ApplyAuthorized(pkt);
                        break;
                    }

                    if (Plugin.LatencyFriendlyDamage
                     && pkt.TargetPlayerId <= (byte)PlayerId.PlayerTwo
                     && MultiplayerSession.IsLocalPlayer((PlayerId)pkt.TargetPlayerId))
                    {
                        break;
                    }

                    DamageAuthority.ApplyAuthorized(pkt);
                    break;
                }

                case PacketType.SceneChange:
                {
                    var pkt = new SceneChangePacket();
                    pkt.Read(r);
                    if (MultiplayerSession.IsHost) break;
                    if (!System.Enum.IsDefined(typeof(Levels), pkt.LevelEnum))
                    {
                        Plugin.Log.LogWarning("[Dispatcher] Ignored invalid level change " + pkt.LevelEnum + ".");
                        break;
                    }

                    SceneInbox.Receive(() =>
                    {
                        RngSync.SetSeed(pkt.RngSeed);
                        ApplyHostMode(pkt.Mode);
                        SceneSyncState.AllowNextClientLevelLoad();
                        SceneLoader.LoadLevel(
                            (Levels)pkt.LevelEnum,
                            ToTransition(pkt.TransitionStart, SceneLoader.Transition.Iris),
                            ToIcon(pkt.Icon),
                            SceneContextCodec.Decode(pkt.ContextKind));
                    });
                    break;
                }

                case PacketType.MenuSceneChange:
                {
                    var pkt = new MenuSceneChangePacket();
                    pkt.Read(r);
                    if (MultiplayerSession.IsHost) break;
                    if (!System.Enum.IsDefined(typeof(Scenes), pkt.SceneEnum))
                    {
                        Plugin.Log.LogWarning("[Dispatcher] Ignored invalid scene change " + pkt.SceneEnum + ".");
                        break;
                    }

                    SceneInbox.Receive(() =>
                    {
                        RngSync.SetSeed(pkt.RngSeed);
                        ApplyHostMode(pkt.Mode);
                        if (System.Enum.IsDefined(typeof(Levels), pkt.CurrentLevel))
                            SceneLoader.SetCurrentLevel((Levels)pkt.CurrentLevel);

                        SceneSyncState.AllowNextClientSceneLoad();
                        SceneLoader.LoadScene(
                            (Scenes)pkt.SceneEnum,
                            ToTransition(pkt.TransitionStart, SceneLoader.Transition.Fade),
                            ToTransition(pkt.TransitionEnd, SceneLoader.Transition.Fade),
                            ToIcon(pkt.Icon),
                            SceneContextCodec.Decode(pkt.ContextKind));
                    });
                    break;
                }

                case PacketType.LevelSync:
                {
                    var pkt = new LevelSyncPacket();
                    pkt.Read(r);
                    if (MultiplayerSession.IsHost) break;

                    switch (pkt.SyncKind)
                    {
                        case LevelSyncKind.Go:
                            LevelReadyGate.OnHostGo(pkt.LevelEnum);
                            break;
                        case LevelSyncKind.Lost:
                            LevelOutcomeSync.OnHostLevelLost(pkt.LevelEnum);
                            break;
                        case LevelSyncKind.Won:
                            LevelOutcomeSync.OnHostLevelWon(pkt.LevelEnum);
                            break;
                        case LevelSyncKind.DiceRoll:
                            DicePalaceSync.OnHostRoll(pkt.LevelEnum, pkt.Tick);
                            break;
                        case LevelSyncKind.EquipMenu:
                            EquipMenuSync.OnHostEquipMenu(pkt.LevelEnum != 0);
                            break;
                    }
                    break;
                }

                case PacketType.SaveMirrorChunk:
                {
                    if (MultiplayerSession.IsHost) break;
                    var pkt = new SaveMirrorChunkPacket();
                    pkt.Read(r);
                    SaveMirror.OnChunkReceived(pkt);
                    break;
                }

                case PacketType.SceneRequest:
                {
                    if (!MultiplayerSession.IsHost) break;
                    // Only the primary guest may steer scenes, not queued extras.
                    if (sourceParticipantId != byte.MaxValue && sourceParticipantId != (byte)PlayerId.PlayerTwo) break;
                    var pkt = new SceneRequestPacket();
                    pkt.Read(r);
                    SceneRequestSync.OnGuestRequest(pkt);
                    break;
                }

                case PacketType.LobbySync:
                {
                    var pkt = new LobbySyncPacket();
                    pkt.Read(r);
                    LoadoutReplicator.Apply(pkt);
                    break;
                }

                case PacketType.SaveSlotSync:
                {
                    if (MultiplayerSession.IsHost) break;
                    var pkt = new SaveSlotSyncPacket();
                    pkt.Read(r);
                    SaveSlotReplicator.Apply(pkt);
                    break;
                }

                case PacketType.SaveProfile:
                {
                    var pkt = new SaveProfilePacket();
                    pkt.Read(r);
                    SessionSync.ApplyRemoteSaveProfile(pkt);
                    break;
                }

                case PacketType.SessionSnapshot:
                {
                    if (MultiplayerSession.IsHost) break;
                    var pkt = new SessionSnapshotPacket();
                    pkt.Read(r);
                    SessionSync.ApplyHostSnapshot(pkt);
                    break;
                }

                case PacketType.SessionSignal:
                {
                    var pkt = new SessionSignalPacket();
                    pkt.Read(r);
                    if (pkt.AppliesTo(RngSync.CurrentSeed))
                        SessionSync.ApplySessionSignal(pkt);
                    break;
                }

                case PacketType.PlayerStatus:
                {
                    var pkt = new PlayerStatusPacket();
                    pkt.Read(r);
                    ParticipantStatusTracker.Receive(pkt);
                    break;
                }

                case PacketType.ReviveGrant:
                {
                    if (!MultiplayerSession.IsClient) break;
                    var pkt = new ReviveGrantPacket();
                    pkt.Read(r);
                    ParticipantReviveController.ApplyGrant(pkt);
                    break;
                }

                case PacketType.SessionStart:
                {
                    if (MultiplayerSession.IsHost) break;
                    var pkt = new SessionStartPacket();
                    pkt.Read(r);
                    if (!MultiplayerSession.IsActive || MultiplayerSession.IsHost)
                        MultiplayerSession.StartAsClient();
                    SessionSync.ApplySessionStart(pkt);
                    if (SceneInbox.HasPending || SceneLoader.CurrentlyLoading)
                        break;

                    if (!pkt.IsInLevel || pkt.CurrentLevel < 0)
                    {
                        if (RngSync.CurrentSeed != pkt.RngSeed)
                            RngSync.SetSeed(pkt.RngSeed);
                        break;
                    }

                    if (!System.Enum.IsDefined(typeof(Levels), pkt.CurrentLevel))
                    {
                        Plugin.Log.LogWarning("[Dispatcher] Ignored invalid session-start level " + pkt.CurrentLevel + ".");
                        break;
                    }

                    // Same level, different seed means a missed retry. Merely
                    // changing the seed would keep the previous attempt's HP.
                    if (IsInLevel(pkt.CurrentLevel) && pkt.RngSeed == RngSync.CurrentSeed)
                        break;

                    RngSync.SetSeed(pkt.RngSeed);
                    SceneSyncState.AllowNextClientLevelLoad();
                    SceneLoader.LoadLevel((Levels)pkt.CurrentLevel, SceneLoader.Transition.Iris);
                    break;
                }

                case PacketType.SceneReady:
                {
                    if (!MultiplayerSession.IsHost) break;
                    var pkt = new SceneReadyPacket();
                    pkt.Read(r);
                    LevelReadyGate.OnGuestSceneReady(pkt);
                    break;
                }

                case PacketType.CommMessage:
                {
                    var pkt = new CommMessagePacket();
                    pkt.Read(r);
                    CommWheel.OnReceived(pkt);
                    break;
                }

                case PacketType.StatsReport:
                {
                    var pkt = new StatsReportPacket();
                    pkt.Read(r);
                    WinStatsCard.OnRemoteStats(pkt);
                    break;
                }

                case PacketType.StateHash:
                {
                    if (MultiplayerSession.IsHost) break;
                    var pkt = new StateHashPacket();
                    pkt.Read(r);
                    DesyncSentinel.OnHostSample(pkt);
                    break;
                }

                // Handshake packets are consumed by SteamNetManager before reaching here
                case PacketType.Hello:
                case PacketType.Welcome:
                case PacketType.Ready:
                case PacketType.VersionReject:
                case PacketType.Ping:
                case PacketType.Pong:
                case PacketType.ReviveRequest:
                    break;

                default:
                    Plugin.Log.LogWarning("[Dispatcher] Unknown packet type: " + type);
                    break;
            }
        }

        /// <summary>
        /// Difficulty is picked on the map by whichever player opened the level
        /// prompt, on each machine separately; the host's pick is the one that
        /// counts, so both peers fight the same HP and patterns.
        /// </summary>
        static void ApplyHostMode(byte mode)
        {
            if (System.Enum.IsDefined(typeof(Level.Mode), (int)mode))
                Level.SetCurrentMode((Level.Mode)mode);
        }

        static bool IsInLevel(int levelEnum)
        {
            try
            {
                return Level.Current != null && (int)Level.Current.CurrentLevel == levelEnum;
            }
            catch
            {
                return false;
            }
        }

        static SceneLoader.Transition ToTransition(byte raw, SceneLoader.Transition fallback)
        {
            return System.Enum.IsDefined(typeof(SceneLoader.Transition), (int)raw)
                ? (SceneLoader.Transition)raw
                : fallback;
        }

        static SceneLoader.Icon ToIcon(byte raw)
        {
            return System.Enum.IsDefined(typeof(SceneLoader.Icon), (int)raw)
                ? (SceneLoader.Icon)raw
                : SceneLoader.Icon.Hourglass;
        }
    }
}

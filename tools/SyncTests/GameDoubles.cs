// The tests compile the actual packet, input, health and revive sources.
// These small stand-ins provide the Unity callbacks and transport without
// requiring a Steam account, loading Unity assemblies or touching a save.
using System;
using System.Collections.Generic;
using System.Reflection;
using CupheadOnline.Net;
using UnityEngine;

public enum PlayerId { PlayerOne, PlayerTwo, None = int.MaxValue }
public enum CupheadButton { Jump }
public class SceneLoader { public class Context { } public static bool CurrentlyLoading; }
public class GauntletContext : SceneLoader.Context
{
    public bool complete;
    public GauntletContext(bool value) => complete = value;
}

namespace UnityEngine
{
    public static class JsonUtility
    {
        static readonly System.Text.Json.JsonSerializerOptions Options = new() { IncludeFields = true };
        public static string ToJson(object value) => System.Text.Json.JsonSerializer.Serialize(value, Options);
        public static T FromJson<T>(string value) => System.Text.Json.JsonSerializer.Deserialize<T>(value, Options);
    }
    public static class Time
    {
        public static float unscaledTime, realtimeSinceStartup, time, fixedTime;
        public static int frameCount = 1;
        public static bool inFixedTimeStep;
    }
    public static class Mathf
    {
        public static int Clamp(int n, int min, int max) => Math.Clamp(n, min, max);
        public static float Clamp(float n, float min, float max) => Math.Clamp(n, min, max);
        public static float Abs(float value) => Math.Abs(value);
        public static float Max(float a, float b) => Math.Max(a, b);
        public static float Min(float a, float b) => Math.Min(a, b);
        public static float Clamp01(float n) => Math.Clamp(n, 0f, 1f);
        public static int Max(int a, int b) => Math.Max(a, b);
    }
    public struct Vector2
    {
        public float x, y;
        public Vector2(float x, float y) { this.x = x; this.y = y; }
        public static Vector2 zero => default;
        public float sqrMagnitude => x*x + y*y;
        public static float Distance(Vector2 a, Vector2 b) => MathF.Sqrt((a-b).sqrMagnitude);
        public static implicit operator Vector2(Vector3 p) => new(p.x, p.y);
        public static Vector2 operator -(Vector2 a, Vector2 b) => new(a.x-b.x, a.y-b.y);
        public static implicit operator Vector3(Vector2 p) => new() { x=p.x, y=p.y };
    }
    public struct Vector3(float x, float y, float z)
    {
        public float x = x, y = y, z = z;
        public static Vector3 Lerp(Vector3 a, Vector3 b, float t) =>
            new(a.x + (b.x-a.x)*t, a.y + (b.y-a.y)*t, a.z + (b.z-a.z)*t);
    }
    public class Transform
    {
        public Vector3 position;
        public string name = "Boss";
        public int Sibling;
        public int GetSiblingIndex() => Sibling;
        public Transform parent;
    }
    public class GameObject
    {
        public bool activeInHierarchy = true;
        public Transform transform = new();
        public string name => transform.name;
        public int GetInstanceID() => GetHashCode();
    }
    public static class Object
    {
        public static DamageReceiver[] Targets = [];
        public static T[] FindObjectsOfType<T>() => Targets as T[] ?? Array.Empty<T>();
        public static void Destroy(GameObject obj) => obj.activeInHierarchy = false;
    }
}

namespace HarmonyLib
{
    public class HarmonyPatch : Attribute { }
    public static class AccessTools
    {
        public static FieldInfo Field(Type t, string name) =>
            t.GetField(name, BindingFlags.Static | BindingFlags.NonPublic | BindingFlags.Public);
        public static MethodInfo Method(Type t, string name) =>
            t.GetMethod(name, BindingFlags.Instance | BindingFlags.NonPublic | BindingFlags.Public);
        public static MethodInfo PropertySetter(Type t, string name) => t.GetProperty(name).GetSetMethod(true);
    }
}

public static class Dialoguer
{
    public static string State;
    public static string GetGlobalVariablesState() => State;
    public static void SetGlobalVariablesState(string value) => State = value;
}
public class Map { public static Map Current; }
public class ShopScene { public static ShopScene Current; }
public class AbstractEquipUI
{
    public static AbstractEquipUI Current;
    public enum ActiveState { Active }
    public ActiveState CurrentState;
}
public class PlayerData
{
    public static bool Initialized;
    public static int CurrentSaveFileIndex;
    internal static PlayerData[] _saveFiles = new PlayerData[3];
    public static PlayerData GetDataForSlot(int index) => _saveFiles[index];
    public static PlayerData Migrate(PlayerData value) => value;
    public string dialoguerState, progress;
    public Coins coinManager;
    public class Coins { public bool hasMigratedCoins = true; }
    public Equipment Loadouts = new();
    public class Equipment
    {
        public int primaryWeapon, secondaryWeapon, super, charm;
        public Equipment GetPlayerLoadout(PlayerId id) => this;
    }
}
public class AbstractPauseGUI { }
public class LevelPauseGUI : AbstractPauseGUI { }
public static class PauseManager
{
    public enum State { Running, Paused }
    public static State state;
    public static void Pause() => state = State.Paused;
    public static void Unpause() => state = State.Running;
}
public class Level
{
    public static Level Current = new();
    public static bool IsTowerOfPowerMain;
    public bool Ending;
    public Timeline timeline = new();
    public class Timeline
    {
        public float damage, health = 900;
        public float Taken => damage;
        public void DealDamage(float amount) => damage += amount;
    }
    public bool Started = true;
    public static bool Won;
    public enum Type { Battle }
    public Type LevelType => Type.Battle;
    public int CurrentLevel => 6;
    public int Losses;
    void _OnLose() { if (CupheadOnline.Sync.LevelOutcomeSync.AllowLoss(this)) { Ending = true; Losses++; } }
    void zHack_OnWin() { Won = true; }
}
public static class PlayerManager
{
    public static bool player1IsMugman;
    public static AbstractPlayerController[] Players;
    public static AbstractPlayerController GetPlayer(PlayerId id) => Players[(int)id];
}
public class PlayerStatsManager
{
    public int Health { get; private set; } = 3;
    public int HealthMax => 3;
    public bool isChalice;
    public float SuperMeter { get; private set; }
    public float SuperMeterMax => 50f;
    public int Deaths;
    public bool PartnerCanSteal => Health > 1;
    public void OnPartnerStealHealth() { if (PartnerCanSteal) Health--; }
    public void SetHP(int n) => Health = n;
    void OnStatsDeath() => Deaths++;
    void OnHealthChanged() { }
    void OnSuperChanged(bool effect) { }
}
public class AbstractPlayerController
{
    public PlayerId id;
    public GameObject gameObject = new();
    public Transform transform = new();
    public PlayerDamageReceiver damageReceiver = new();
    public Vector2 center => new(transform.position.x, transform.position.y);
    public PlayerStatsManager stats = new();
    public bool IsDead => stats.Health <= 0;
    public int Revives;
    protected void OnPreRevive(Vector3 pos) { stats.SetHP(1); transform.position = pos; }
    protected void OnRevive(Vector3 pos) { Revives++; gameObject.activeInHierarchy = true; }
}
public class PlanePlayerController : AbstractPlayerController { }
public class LevelPlayerController : AbstractPlayerController
{
    public Motor motor = new();
    public class Motor { public void OnChaliceRevive() { } }
}
public class ExtraParticipantDeathBubbleTag { }
public class PlayerDeathEffect
{
    public T GetComponent<T>() where T : class => null;
    public bool exiting;
    public PlayerId playerId;
    public Transform transform = new();
    public GameObject gameObject = new();
}
public class DamageDealer
{
    public enum Direction { Neutral, Left, Right }
    public enum DamageSource { Neutral, Enemy, Ex, SmallPlane, Super, Pit }
    public class DamageInfo
    {
        public float damage;
        public float stoneTime { get; private set; }
        public DamageSource damageSource;
        public Direction direction;
        public Vector2 origin;
        public void SetStoneTime(float value) => stoneTime = value;
        public DamageInfo(float dmg, Direction dir, Vector2 pos, DamageSource src)
        { damage = dmg; damageSource = src; direction = dir; origin = pos; stoneTime = -1; }
    }
}
public class PlayerDamageReceiver
{
    public int Hits;
    public void TakeDamage(DamageDealer.DamageInfo info) => Hits++;
    public T GetComponent<T>() where T : class => null;
}
namespace CupheadOnline
{
    public static class Plugin
    {
        public static SteamNetManager Net = new();
        public static string EnemySyncExcludeNames = "";
        public static bool LatencyFriendlyDamage = true;
        public static bool EnableSharedPause = true, EnableLevelReadyGate = true;
        public static bool EnableDesyncSentinel = true;
        public static class Log
        {
            public static void LogInfo(string message) { }
            public static void LogWarning(string message) { }
        }
        public static void LogVerbose(string reason) => throw new Exception(reason);
    }
    public static class MultiplayerSession
    {
        public static bool IsActive = true, IsHost = true;
        public static bool IsClient => !IsHost;
        public static uint Tick = 50;
        public static PlayerId LocalId => IsHost ? PlayerId.PlayerOne : PlayerId.PlayerTwo;
        public static PlayerId RemoteId => IsHost ? PlayerId.PlayerTwo : PlayerId.PlayerOne;
        public static PlayerId GetPrimaryRemoteGameplayId() => RemoteId;
        public static bool IsBodyOwnedLocally(PlayerId id) => Plugin.LatencyFriendlyDamage ? id == LocalId : IsHost;
        public static event Action OnSessionEnded;
        public static event Action OnSessionStarted;
        public static void Start() => OnSessionStarted?.Invoke();
        public static void End() => OnSessionEnded?.Invoke();
    }
}
namespace CupheadOnline.Sync
{
    public static class LocalDevSession { public static bool IsActive; }
    public static class BossHealthScaler { public static bool IsActive; public static float CurrentMultiplier = 1; }
    public static class RngSync { public static uint CurrentSeed = 111; public static bool IsSeeded = true; }
    public static class ExtraParticipantTracker
    {
        public static bool TryGetPosition(byte id, out Vector2 pos) { pos = default; return false; }
    }
}
namespace CupheadOnline.Net
{
    public class SteamNetManager
    {
        public bool IsConnected = true;
        public int Latency;
        public List<BossHitPacket> Hits = new();
        public List<BossStatePacket> Bosses = new();
        public List<EnemyStatePacket> Enemies = new();
        public void SendBossHit(ref BossHitPacket p) => Hits.Add(p);
        public void SendBossState(ref BossStatePacket p) => Bosses.Add(p);
        public void SendEnemyState(ref EnemyStatePacket p) => Enemies.Add(p);
        public readonly List<LevelSyncPacket> Outcomes = new();
        public void SendSaveMirrorChunk(ref SaveMirrorChunkPacket p) { }
        public void SendStateHash(ref StateHashPacket p) { }
        public void SendSceneReady(ref SceneReadyPacket p) { }
        public void SendSessionSignal(ref SessionSignalPacket p) { }
        public void SendLevelSync(ref LevelSyncPacket p) => Outcomes.Add(p);
        public readonly List<PlayerStatusPacket> Statuses = new();
        public readonly List<ReviveGrantPacket> Grants = new();
        public readonly List<ReviveRequestPacket> Requests = new();
        public readonly List<DonationResultPacket> Receipts = new();
        public bool CanSendGrant = true;
        public void SendPlayerStatus(ref PlayerStatusPacket p) => Statuses.Add(p);
        public void SendReviveRequest(ref ReviveRequestPacket p) => Requests.Add(p);
        public void SendDonationResult(ref DonationResultPacket p) => Receipts.Add(p);
        public bool SendReviveGrantToParticipant(byte id, ref ReviveGrantPacket p)
        {
            if (!CanSendGrant) return false;
            Grants.Add(p);
            return true;
        }
    }
}

namespace CupheadOnline.UI
{
    static class ConnectionHUD { public static void Show(string message) { } }
}
namespace CupheadOnline.Sync
{
    static class SessionSync
    {
        public static bool HasTrackedSave = true;
        public static byte TrackedSaveSlot = 1;
        public static int Recoveries;
        public static void RequestRecovery() => Recoveries++;
    }
}

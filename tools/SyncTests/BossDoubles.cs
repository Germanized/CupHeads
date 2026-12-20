using System;
using CupheadOnline.Sync;
using UnityEngine;

namespace UnityEngine
{
    public static class Random
    {
        public struct State { public int Next; }
        public static State state;
        public static void InitState(int seed) => state.Next = seed;
        public static int Draw() => state.Next++;
    }
    public struct AnimatorStateInfo
    {
        public int fullPathHash;
        public float normalizedTime, length;
        public bool loop;
    }

    public class Animator
    {
        public float speed = 1;
        public bool isActiveAndEnabled = true, Transition;
        public int layerCount = 1, Plays;
        public int GetInstanceID() => GetHashCode();
        public AnimatorStateInfo State = new() { length = 1f, fullPathHash = 11 };
        public AnimatorStateInfo GetCurrentAnimatorStateInfo(int layer) => State;
        public bool IsInTransition(int layer) => Transition;
        public bool HasState(int layer, int hash) => hash > 0;
        public void Play(int hash, int layer, float time)
        {
            State.fullPathHash = hash;
            State.normalizedTime = time;
            Plays++;
        }
    }
}

public class DamageReceiver
{
    public enum Type { Enemy, Other }
    public Type type = Type.Enemy;
    public GameObject gameObject = new();
    public bool enabled = true, IsHitPaused;
    public Animator Animator = new();
    public T GetComponentInChildren<T>() where T : class => Animator as T;
    public int GetInstanceID() => GetHashCode();
    public event Action<DamageDealer.DamageInfo> OnDamageTaken;
    public void TakeDamage(DamageDealer.DamageInfo info)
    {
        if (enabled && BossCombat.AllowHit(this, info)) OnDamageTaken?.Invoke(info);
    }
}

public sealed class SeparateTarget
{
    float hp = 100;
    public float Health => hp;
    public int Deaths;
    public event Action<float> OnDamageTakenEvent;
    public void Hit(DamageDealer.DamageInfo info)
    {
        OnDamageTakenEvent?.Invoke(info.damage);
        hp -= info.damage;
        if (hp <= 0) Deaths++;
    }
}

public enum Attack { Jump, Volley, Seeds }

// Deliberately keep private fields in base types to exercise the reflection
// paths used for the game's generic level properties and state classes.
public abstract class NativeState
{
    int patternIndex;
    public float healthTrigger;
    public Attack[] patterns = [Attack.Jump, Attack.Seeds, Attack.Volley];
    public int Cursor => patternIndex;
    public void Advance() => patternIndex = (patternIndex + 1) % patterns.Length;
}

public sealed class TestState : NativeState { }

public abstract class NativeProperties
{
    public float TotalHealth = 900;
    public float CurrentHealth { get; set; } = 900;
    int stateIndex;
    TestState[] states = [new() { healthTrigger = 1f }, new() { healthTrigger = 0.5f }];
    public int Changes, Knockouts;
    public int Phase => stateIndex;
    public TestState State(int i) => states[i];
    public event Action<float> OnBossDamaged;
    public void Hit(DamageDealer.DamageInfo info) => DealDamage(info.damage);
    public void DealDamage(float amount)
    {
        CurrentHealth -= amount;
        OnBossDamaged?.Invoke(amount);
        if (CurrentHealth <= 0) { Knockouts++; return; }
        int phase = CurrentHealth / TotalHealth < states[1].healthTrigger ? 1 : 0;
        if (phase != stateIndex) { stateIndex = phase; Changes++; }
    }
}

public sealed class TestProperties : NativeProperties { }
public sealed class TestBattle : Level
{
    public TestProperties properties = new();
    public TestBattle() => properties.OnBossDamaged += timeline.DealDamage;
}

using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Security.Cryptography;
using System.Text;
using Newtonsoft.Json;
using Newtonsoft.Json.Converters;
using Newtonsoft.Json.Linq;
using Newtonsoft.Json.Serialization;
using System.Reflection;

namespace CuteDefense.Production
{
    // Engine-independent data. The Unity adapter and batch runner read these same objects.
    public enum CapabilityStatus { Planned, Implemented, Verified, Retired }
    public enum AttackKind { Direct, Blast, Rolling, Beam }
    public enum TargetMode { First, Armor, Support }
    public enum MechanismKind { Rotor, Slide }
    public enum ProductionState { Draft, Compiled, Validated, Solved, Robust, CalibrationReview, ReadyForReview, Accepted, Rejected, SearchExhausted, NeedsCapability }
    public enum CheckState { Untested, Pass, Fail, Invalidated, Inconclusive }

    [Serializable]
    public struct Point3
    {
        public double x, y, z;
        public Point3(double x, double y, double z) { this.x = x; this.y = y; this.z = z; }
        public static Point3 operator +(Point3 a, Point3 b) { return new Point3(a.x+b.x, a.y+b.y, a.z+b.z); }
        public static Point3 operator -(Point3 a, Point3 b) { return new Point3(a.x-b.x, a.y-b.y, a.z-b.z); }
        public static Point3 operator *(Point3 a, double s) { return new Point3(a.x*s, a.y*s, a.z*s); }
        [JsonIgnore] public double Length { get { return Math.Sqrt(x*x+y*y+z*z); } }
        public static double Dot(Point3 a, Point3 b) { return a.x*b.x+a.y*b.y+a.z*b.z; }
        public static double Distance(Point3 a, Point3 b) { return (a-b).Length; }
        public override string ToString() { return string.Format(CultureInfo.InvariantCulture, "({0:F3},{1:F3},{2:F3})", x,y,z); }
    }
    [Serializable]
    public sealed class EnemyDefinition
    {
        public string id, name;
        public CapabilityStatus status;
        public double hp, speed, armor;
        public int bounty, leak, weight;
        public bool support;
    }
    [Serializable]
    public sealed class WeaponDefinition
    {
        public string id, family, name, parentId;
        public CapabilityStatus status;
        public int tier, cost, targets;
        public AttackKind attack;
        public double damage, interval, range, radius, armorIgnore, projectileSpeed, travelLength;
        public double slow, slowDuration, corrosion, corrosionDuration, stun;
        public double focusAfter, focusedDamage;
    }
    [Serializable]
    public sealed class MechanismDefinition
    {
        public string id, name;
        public CapabilityStatus status;
        public MechanismKind kind;
        public double animation, cooldown;
    }
    [Serializable]
    public sealed class RuleCatalog
    {
        public string schemaVersion, rulesVersion, catalogVersion;
        public double tickSeconds, refundFraction, maxSlow;
        public EnemyDefinition[] enemies;
        public WeaponDefinition[] weapons;
        public MechanismDefinition[] mechanisms;
    }
    [Serializable]
    public sealed class RouteNode
    {
        public string id;
        public Point3 position;
    }
    [Serializable]
    public sealed class RouteEdge
    {
        public string id, from, to;
        public Point3[] points;
        public double width;
    }
    [Serializable]
    public sealed class TowerSlot
    {
        public string id, baseWeapon;
        public Point3 position;
        public string[] upgrades;
        public TargetMode targetMode;
    }
    [Serializable]
    public sealed class MechanismSlot
    {
        public string id, definition, node;
        public string[] exits;
        public int initialExit;
    }
    [Serializable]
    public sealed class SpawnGroup
    {
        public string enemy;
        public int count;
        public double at, gap;
    }
    [Serializable]
    public sealed class WaveSpec
    {
        public string id, intent;
        public SpawnGroup[] groups;
        public int reward;
    }
    [Serializable]
    public sealed class SolidBox
    {
        public string id;
        public Point3 center, size;
    }
    [Serializable]
    public sealed class LevelSpec
    {
        public string schemaVersion, id, parentId, rulesVersion, catalogVersion, title, intent;
        public int seed, initialGold, initialLives;
        public string[] unlockedWeapons;
        public string[] knownEnemies;
        public string entry, exit;
        public Point3 bounds;
        public RouteNode[] nodes;
        public RouteEdge[] roads;
        public TowerSlot[] towers;
        public MechanismSlot[] mechanisms;
        public SolidBox[] obstacles;
        public WaveSpec[] waves;
    }
    [Serializable]
    public sealed class BatchRequest
    {
        public string id, rulesVersion, catalogVersion, intent;
        public int seed, candidateBudget, revisionBudget, simulationBudget;
        public string[] enemyIds, weaponIds, mechanismIds;
    }
    [Serializable]
    public sealed class CheckResult
    {
        public string id, scope, message;
        public CheckState state;
    }
    [Serializable]
    public sealed class EvaluationRecord
    {
        public string levelId, inputHash, catalogHash, evaluatorVersion, environment;
        public ProductionState state;
        public List<CheckResult> checks = new List<CheckResult>();
    }
    [Serializable]
    public sealed class FeedbackRecord
    {
        public string levelId, inputHash, comment, runId, hypothesis, change;
        public bool accepted;
        public int attempt;
    }
    public static class ProductionJson
    {
        sealed class FieldContractResolver : DefaultContractResolver
        {
            protected override JsonProperty CreateProperty(MemberInfo member, MemberSerialization serialization)
            {
                var property=base.CreateProperty(member,serialization);
                if(member is FieldInfo) property.Required=Required.AllowNull;
                return property;
            }
        }
        public const string SchemaVersion = "1.0";
        static readonly JsonSerializerSettings Settings = new JsonSerializerSettings
        {
            MissingMemberHandling = MissingMemberHandling.Error,
            TypeNameHandling = TypeNameHandling.None,
            Culture = CultureInfo.InvariantCulture,
            Converters = new List<JsonConverter> { new StringEnumConverter { AllowIntegerValues = false } },
            MaxDepth = 64
            ,ContractResolver = new FieldContractResolver()
        };
        public static T Read<T>(string json)
        {
            using (var reader = new JsonTextReader(new StringReader(json)))
            {
                reader.DateParseHandling = DateParseHandling.None;
                var token = JToken.Load(reader, new JsonLoadSettings { DuplicatePropertyNameHandling = DuplicatePropertyNameHandling.Error });
                if (reader.Read()) throw new JsonException("Trailing JSON content");
                RequireFinite(token);
                var result = token.ToObject<T>(JsonSerializer.Create(Settings));
                if (result == null) throw new JsonException("Root cannot be null");
                return result;
            }
        }
        static void RequireFinite(JToken token)
        {
            if (token.Type == JTokenType.Float)
            {
                double value = token.Value<double>();
                if (double.IsNaN(value) || double.IsInfinity(value)) throw new JsonException("Nonfinite number");
            }
            foreach (var child in token.Children()) RequireFinite(child);
        }
        public static string Write(object value) { return JsonConvert.SerializeObject(value, Formatting.Indented, Settings); }
        public static string Hash(object value)
        {
            using (var hash = SHA256.Create())
                return BitConverter.ToString(hash.ComputeHash(Encoding.UTF8.GetBytes(Write(value)))).Replace("-", "").ToLowerInvariant();
        }
        public static T Clone<T>(T value) { return Read<T>(Write(value)); }
    }
}

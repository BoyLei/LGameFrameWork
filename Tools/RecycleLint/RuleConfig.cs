using System.Text.Json;
using System.Text.Json.Serialization;

internal sealed record RuleConfig([property: JsonRequired] bool Enabled, [property: JsonRequired] RuleSet Rules)
{
    public static RuleConfig Read(string path)
    {
        using var stream = File.OpenRead(path);
        var options = new JsonSerializerOptions
        {
            PropertyNamingPolicy = JsonNamingPolicy.CamelCase,
            UnmappedMemberHandling = JsonUnmappedMemberHandling.Disallow,
            AllowDuplicateProperties = false
        };

        RuleConfig config = JsonSerializer.Deserialize<RuleConfig>(stream, options)
            ?? throw new JsonException("必须提供规则配置。");
        LeaseRule rule = config.Rules?.OnRelease ?? throw new JsonException("必须提供 rules.onRelease。");
        if (config.Rules.EntityHookCreation == null)
        {
            throw new JsonException("必须提供 rules.entityHookCreation。");
        }

        if (config.Rules.FactorySubmission == null)
        {
            throw new JsonException("必须提供 rules.factorySubmission。");
        }

        if (rule.Exemptions == null)
        {
            throw new JsonException("onRelease.exemptions 必须是对象；无例外时写 {}。");
        }

        foreach (var (type, exemption) in rule.Exemptions)
        {
            if (string.IsNullOrWhiteSpace(type) || exemption == null || string.IsNullOrWhiteSpace(exemption.Reason) ||
                exemption.SkipMembers == null || exemption.SkipMembers.Length == 0 ||
                exemption.SkipMembers.Any(name => string.IsNullOrWhiteSpace(name) || name.Contains('*')) ||
                exemption.SkipMembers.Distinct(StringComparer.Ordinal).Count() != exemption.SkipMembers.Length)
            {
                throw new JsonException($"例外 {type} 需要具体且不重复的成员名与原因；不允许通配符。");
            }
        }

        if (rule.CleanupChecks == null)
        {
            throw new JsonException("onRelease.cleanupChecks 必须是对象；无替代入口时写 {}。");
        }

        foreach (var (type, checks) in rule.CleanupChecks)
        {
            if (string.IsNullOrWhiteSpace(type) || checks == null || checks.Any(check =>
                check == null || string.IsNullOrWhiteSpace(check.Method) || check.Members == null ||
                check.Members.Length == 0 || check.Members.Any(name => string.IsNullOrWhiteSpace(name) || name.Contains('*')) ||
                (check.Owner != null && (string.IsNullOrWhiteSpace(check.Owner) || string.IsNullOrWhiteSpace(check.Receiver))) ||
                (check.BeforeOwner != null && string.IsNullOrWhiteSpace(check.BeforeCall)) ||
                (check.ScopeFlag && (check.Members.Length != 1 || check.Owner != null || check.Receiver != null ||
                    check.BeforeCall != null || check.ExpectTrue))) ||
                checks.SelectMany(check => check.Members).Distinct(StringComparer.Ordinal).Count() !=
                    checks.Sum(check => check.Members.Length) ||
                (rule.Exemptions.TryGetValue(type, out var exemption) &&
                    checks.SelectMany(check => check.Members).Intersect(exemption.SkipMembers, StringComparer.Ordinal).Any()))
            {
                throw new JsonException($"{type} 的替代清理入口重复、缺项或与豁免冲突。");
            }
        }

        return config;
    }
}

internal sealed record RuleSet(
    [property: JsonRequired] LeaseRule OnRelease,
    [property: JsonRequired] RuleSwitch EntityHookCreation,
    [property: JsonRequired] RuleSwitch FactorySubmission);
internal sealed record RuleSwitch([property: JsonRequired] bool Enabled);
internal sealed record LeaseRule(
    [property: JsonRequired] bool Enabled,
    [property: JsonRequired] bool AutoFix,
    [property: JsonRequired] Dictionary<string, MemberExemption> Exemptions,
    [property: JsonRequired] Dictionary<string, CleanupCheck[]> CleanupChecks);
internal sealed record MemberExemption([property: JsonRequired] string Reason, [property: JsonRequired] string[] SkipMembers);

internal sealed record CleanupCheck(
    [property: JsonRequired] string[] Members,
    [property: JsonRequired] string Method,
    string Owner,
    string Receiver,
    string BeforeCall,
    string BeforeOwner,
    bool ExpectTrue,
    bool ScopeFlag);

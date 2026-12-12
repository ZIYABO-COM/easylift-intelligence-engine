using System.Globalization;
using EasyLift.Application.Features.Intelligence.Contracts;

namespace EasyLift.Application.Features.Intelligence.Extensions;

/// <summary>
/// P05 (EL-W05-03, contract §5): checks that the evaluator's extension answer is safe to show. The JSON shape is checked
/// when the answer is read (unknown or missing fields are rejected). This class checks what a schema cannot — the same
/// rules as the reference check_extension_evaluation_semantics in the evaluator: the answer belongs to this request,
/// answers exactly the lines .NET sent, uses only known keys, and claims only what the facts support (every conflict
/// is an exact overlap with a confirmed commitment of that line's unit; readiness is never verified; replacements are
/// eligible and never verified). Any error = the answer is not used (503).
/// </summary>
public static class ExtensionEvaluationValidator
{
    private static readonly HashSet<string> States = new(StringComparer.Ordinal)
        { "no_conflict_found", "conflict_confirmed", "conditional", "not_assessable" };

    private static readonly HashSet<string> Reasons = new(StringComparer.Ordinal)
    {
        "unit_not_selected", "line_not_assessable", "confirmed_commitment_overlaps", "provisional_hold_overlaps",
        "release_not_evidenced", "supplier_cover_unconfirmed"
    };

    private static readonly HashSet<string> Conditions = new(StringComparer.Ordinal)
    {
        "readiness_unverified", "unit_status_needs_check", "adjacent_commitment", "provisional_hold_in_window",
        "release_not_evidenced", "supplier_cover_unconfirmed", "fit_unverified", "unit_swap_required"
    };

    private static readonly HashSet<string> NextChecks = new(StringComparer.Ordinal)
    {
        "select_unit_on_order", "review_conflicting_commitment", "confirm_provisional_hold", "confirm_unit_return",
        "confirm_supplier_extension", "confirm_unit_readiness"
    };

    private static readonly string[] ReplacementConditions = { "fit_unverified", "readiness_unverified", "unit_swap_required" };

    private static int Rank(string state) => state switch
    {
        "conflict_confirmed" => 0, "conditional" => 1, "no_conflict_found" => 2, _ => 3
    };

    /// <summary>Returns the problems found. An empty list means the answer is safe to use.</summary>
    public static IReadOnlyList<string> Validate(OrderExtensionInput input, OrderExtensionEvaluation ev)
    {
        var errors = new List<string>();
        if (ev.Kind != "order_extension_evaluation") errors.Add("kind");
        if (ev.SchemaVersion != input.SchemaVersion) errors.Add("schemaVersion not echoed");
        if (ev.RuleVersion != input.RuleVersion) errors.Add("ruleVersion not echoed");
        if (ev.CorrelationId != input.CorrelationId) errors.Add("correlationId not echoed");
        if (!ev.Lines.Select(l => l.ObligationKey).SequenceEqual(input.Obligations.Select(o => o.ObligationKey)))
        {
            errors.Add("lines do not match the input obligations (one per obligation, same order)");
            return errors;
        }

        DateOnly D(string s) => DateOnly.ParseExact(s, "yyyy-MM-dd", CultureInfo.InvariantCulture);
        (DateOnly S, DateOnly E) W(DateWindowDto w) => (D(w.StartDate), D(w.EndDateExclusive));
        (DateOnly? S, DateOnly? E) Iv(OpenIntervalDto i)
            => (i.StartDate is null ? null : D(i.StartDate), i.EndDateExclusive is null ? null : D(i.EndDateExclusive));
        (DateOnly S, DateOnly E)? Clip((DateOnly? S, DateOnly? E) a, (DateOnly S, DateOnly E) b)
        {
            var s = a.S is null || a.S.Value < b.S ? b.S : a.S.Value;
            var e = a.E is null || a.E.Value > b.E ? b.E : a.E.Value;
            return s < e ? (s, e) : null;
        }
        bool Covered(List<DateWindowDto> cover, (DateOnly S, DateOnly E) w)
            => cover.Select(W).Any(c => c.S <= w.S && c.E >= w.E);

        var window = W(input.Scenario.AdditionalWindow);
        var current = D(input.Scenario.CurrentLastDay);
        var commitments = input.Commitments.ToDictionary(c => c.CommitmentKey, StringComparer.Ordinal);
        var obligations = input.Obligations.ToDictionary(o => o.ObligationKey, StringComparer.Ordinal);
        var evidence = input.Evidence.Select(e => e.EvidenceKey).ToHashSet(StringComparer.Ordinal);
        var firstConflicts = new List<DateOnly>();

        try
        {
            if (!States.Contains(ev.Outcome)) errors.Add($"unknown outcome {ev.Outcome}");
            foreach (var r in ev.OutcomeReasons.Where(r => !Reasons.Contains(r))) errors.Add($"unknown outcome reason {r}");

            foreach (var line in ev.Lines)
            {
                var o = obligations[line.ObligationKey];
                var where = $"line {line.ObligationKey}";
                if (!States.Contains(line.State)) errors.Add($"{where}: unknown state");
                if (!NextChecks.Contains(line.NextCheck)) errors.Add($"{where}: unknown next check");
                foreach (var r in line.ReasonCodes.Where(r => !Reasons.Contains(r))) errors.Add($"{where}: unknown reason {r}");
                foreach (var c in line.Conditions.Where(c => !Conditions.Contains(c))) errors.Add($"{where}: unknown condition {c}");
                foreach (var k in line.EvidenceKeys.Where(k => !evidence.Contains(k))) errors.Add($"{where}: unknown evidence {k}");
                foreach (var k in line.AdjacentCommitmentKeys.Where(k => !commitments.ContainsKey(k))) errors.Add($"{where}: unknown adjacent commitment");

                if (o.UnitKey is null)
                {
                    if (line.State != "not_assessable" || !line.ReasonCodes.Contains("unit_not_selected"))
                        errors.Add($"{where}: a line without a unit must be not_assessable (unit_not_selected)");
                    continue;
                }
                if (line.State == "not_assessable") errors.Add($"{where}: a line with a unit is assessable");

                foreach (var h in line.Conflicts)
                    CheckHold(where, "conflicts", h.CommitmentKey, "confirmed", h.Overlap);
                foreach (var h in line.OtherHolds)
                {
                    if (h.HoldClass is not ("provisional" or "release_unverified")) errors.Add($"{where}: otherHolds hold class {h.HoldClass}");
                    CheckHold(where, "otherHolds", h.CommitmentKey, h.HoldClass, h.Overlap);
                }

                void CheckHold(string w, string kind, string key, string expectedClass, DateWindowDto overlap)
                {
                    if (!commitments.TryGetValue(key, out var c) || c.UnitKey != o.UnitKey)
                    {
                        errors.Add($"{w}: {kind} names a commitment of another unit or an unknown one");
                        return;
                    }
                    if (c.HoldClass != expectedClass) errors.Add($"{w}: {key} has hold class {c.HoldClass}");
                    if (Clip(Iv(c.Interval), window) != W(overlap)) errors.Add($"{w}: overlap of {key} is not its exact clip to the window");
                }

                if ((line.State == "conflict_confirmed") != (line.Conflicts.Count > 0))
                    errors.Add($"{where}: conflict_confirmed if and only if a confirmed commitment overlaps");
                if (line.State == "no_conflict_found" && line.OtherHolds.Count > 0)
                    errors.Add($"{where}: no_conflict_found with a provisional or unverified hold");
                if (line.State == "no_conflict_found" && o.Ownership == "supplier" && !Covered(o.SupplierCover, window))
                    errors.Add($"{where}: no_conflict_found for a supplier unit without supplier cover");
                if (!line.Conditions.Contains("readiness_unverified"))
                    errors.Add($"{where}: readiness is never verified in v1 (readiness_unverified missing)");

                if (line.Conflicts.Count > 0)
                {
                    var first = line.Conflicts.Min(h => D(h.Overlap.StartDate));
                    firstConflicts.Add(first);
                    var free = first.AddDays(-1);
                    var expected = free > current ? IntelligenceJson.Date(free) : null;
                    if (line.LastFreeDay != expected) errors.Add($"{where}: lastFreeDay must be the day before the first conflict");
                }
                else if (line.LastFreeDay is not null)
                {
                    errors.Add($"{where}: lastFreeDay only for a conflict");
                }
            }

            var states = ev.Lines.Select(l => l.State).ToList();
            var assessable = states.Where(s => s != "not_assessable").ToList();
            var expectedOutcome = assessable.Count == 0 ? "not_assessable" : assessable.OrderBy(Rank).First();
            if (expectedOutcome == "no_conflict_found" && assessable.Count < states.Count) expectedOutcome = "conditional";
            if (ev.Outcome != expectedOutcome) errors.Add($"outcome must be {expectedOutcome}");

            var alt = ev.Alternatives;
            var shortened = alt.ShortenedExtension;
            if (firstConflicts.Count > 0)
            {
                var day = firstConflicts.Min().AddDays(-1);
                if (day > current)
                {
                    if (shortened is null || shortened.ProposedLastDay != IntelligenceJson.Date(day) || alt.ShortenedNotOfferedReason is not null)
                        errors.Add($"shortenedExtension must end on {IntelligenceJson.Date(day)}");
                    else if (W(shortened.AdditionalWindow) != (window.S, day.AddDays(1)))
                        errors.Add("shortenedExtension window must start with the additional window");
                }
                else if (shortened is not null || alt.ShortenedNotOfferedReason != "conflict_starts_on_first_additional_day")
                {
                    errors.Add("no shortened extension when the conflict starts on the first additional day");
                }
            }
            else if (shortened is not null || alt.ShortenedNotOfferedReason != "no_confirmed_conflict")
            {
                errors.Add("a shortened extension is offered only for a confirmed conflict");
            }
            if (shortened is not null)
            {
                foreach (var c in shortened.Conditions.Where(c => !Conditions.Contains(c))) errors.Add($"shortened: unknown condition {c}");
                foreach (var k in shortened.EvidenceKeys.Where(k => !evidence.Contains(k))) errors.Add($"shortened: unknown evidence {k}");
            }

            var conflictLines = ev.Lines.Where(l => l.State == "conflict_confirmed").Select(l => l.ObligationKey).ToHashSet(StringComparer.Ordinal);
            if (!alt.Replacements.Select(r => r.ObligationKey).ToHashSet(StringComparer.Ordinal).SetEquals(conflictLines)
                || alt.Replacements.Count != conflictLines.Count)
                errors.Add("replacements are listed exactly for the conflict lines");
            var candidates = input.ReplacementCandidates.ToDictionary(c => c.UnitKey, StringComparer.Ordinal);
            foreach (var r in alt.Replacements)
            {
                if (r.NoneFound != (r.Candidates.Count == 0)) errors.Add($"replacement {r.ObligationKey}: noneFound must match an empty candidate list");
                if (r.Candidates.Count > 5) errors.Add($"replacement {r.ObligationKey}: at most 5 candidates");
                var swap = W(r.SwapWindow);
                foreach (var c in r.Candidates)
                {
                    if (!candidates.TryGetValue(c.UnitKey, out var cand) || !cand.ForObligationKeys.Contains(r.ObligationKey)
                        || cand.UnitStatusClass == "not_ready")
                    {
                        errors.Add($"replacement {r.ObligationKey}: {c.UnitKey} is not an eligible candidate for this line");
                        continue;
                    }
                    if (input.Commitments.Any(x => x.UnitKey == c.UnitKey && Clip(Iv(x.Interval), swap) is not null))
                        errors.Add($"replacement {r.ObligationKey}: {c.UnitKey} is committed inside the swap window");
                    if (!ReplacementConditions.All(c.Conditions.Contains))
                        errors.Add($"replacement {r.ObligationKey}: a replacement is never verified");
                    foreach (var k in c.EvidenceKeys.Where(k => !evidence.Contains(k))) errors.Add($"replacement: unknown evidence {k}");
                }
            }
        }
        catch (Exception ex) when (ex is FormatException or KeyNotFoundException or ArgumentException)
        {
            errors.Add("malformed date or key in the evaluation");
        }
        return errors;
    }
}

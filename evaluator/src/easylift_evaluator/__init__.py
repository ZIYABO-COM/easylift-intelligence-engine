"""EasyLift Intelligence evaluator.

A pure, deterministic calculation engine. It receives scoped facts from the
EasyLift .NET API, evaluates owned-fleet coverage and returns a typed result.

It has NO database driver, NO ERP credentials and NO network access to EasyLift.
"""

ENGINE_VERSION = "0.1.0"
SCHEMA_VERSION = "1.0"
SUPPORTED_RULE_VERSIONS = frozenset({"EL-QUOTE-1.0"})
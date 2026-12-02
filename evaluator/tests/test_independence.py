"""G-PLUGIN-01 / G-PLUGIN-02 (evaluator side): no database driver, no ERP access, no EasyLift dependency."""

import ast
import re
from pathlib import Path

import easylift_evaluator

PACKAGE_DIR = Path(easylift_evaluator.__file__).resolve().parent
PYPROJECT = PACKAGE_DIR.parents[1] / "pyproject.toml"

FORBIDDEN_MODULES = {
    "sqlite3", "psycopg", "psycopg2", "asyncpg", "pyodbc", "pymssql", "sqlalchemy", "django",
    "pymysql", "mysql", "cx_Oracle", "oracledb", "requests", "urllib", "http", "socket", "subprocess",
}


def _imported_modules():
    for path in PACKAGE_DIR.rglob("*.py"):
        tree = ast.parse(path.read_text(encoding="utf-8"))
        for node in ast.walk(tree):
            if isinstance(node, ast.Import):
                for alias in node.names:
                    yield path.name, alias.name.split(".")[0]
            elif isinstance(node, ast.ImportFrom) and node.module and node.level == 0:
                yield path.name, node.module.split(".")[0]


def test_no_database_or_outbound_network_imports():
    bad = [(f, m) for f, m in _imported_modules() if m in FORBIDDEN_MODULES]
    assert bad == [], f"forbidden imports found: {bad}"


def test_no_database_driver_in_declared_dependencies():
    text = PYPROJECT.read_text(encoding="utf-8").lower()
    deps = re.search(r"dependencies\s*=\s*\[(.*?)\]", text, re.S).group(1)
    for driver in ("psycopg", "asyncpg", "pyodbc", "pymssql", "sqlalchemy", "mysql", "oracledb"):
        assert driver not in deps


def test_no_connection_strings_or_credentials_in_source():
    pattern = re.compile(r"(Server=|Host=|Password=|Pwd=|User Id=|ConnectionString|Data Source=)", re.I)
    hits = [p.name for p in PACKAGE_DIR.rglob("*.py") if pattern.search(p.read_text(encoding="utf-8"))]
    assert hits == []
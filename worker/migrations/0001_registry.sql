CREATE TABLE IF NOT EXISTS tower_registry (
  tower_id TEXT PRIMARY KEY,
  owner_id TEXT NOT NULL,
  token_hash TEXT NOT NULL UNIQUE,
  created_at INTEGER NOT NULL DEFAULT (unixepoch()),
  revoked INTEGER NOT NULL DEFAULT 0 CHECK(revoked IN (0,1))
);

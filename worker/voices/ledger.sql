CREATE TABLE IF NOT EXISTS floor_voice_v1 (
  day INTEGER NOT NULL,
  scene TEXT NOT NULL,
  started INTEGER NOT NULL,
  units INTEGER NOT NULL,
  answer TEXT,
  PRIMARY KEY(day, scene)
);

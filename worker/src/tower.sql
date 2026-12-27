-- Each SQLite database belongs to exactly one named tower. The current client
-- supplies a bounded checkpoint. Do not fan it out into a write per person.
CREATE TABLE IF NOT EXISTS latest (
  id INTEGER PRIMARY KEY CHECK(id=1),
  revision INTEGER NOT NULL, payload TEXT NOT NULL,
  saved_at INTEGER NOT NULL, catchup_minutes INTEGER NOT NULL DEFAULT 0,
  last_story_at INTEGER NOT NULL DEFAULT 0,
  last_archive_at INTEGER NOT NULL DEFAULT 0,
  story TEXT NOT NULL, story_source TEXT NOT NULL
);
CREATE TABLE IF NOT EXISTS energy (
  day INTEGER PRIMARY KEY, rating TEXT NOT NULL, kwh INTEGER NOT NULL,
  comfort INTEGER NOT NULL CHECK(comfort BETWEEN 0 AND 100), controls INTEGER NOT NULL
);
CREATE TABLE IF NOT EXISTS spaces (
  id INTEGER PRIMARY KEY, level INTEGER NOT NULL, bay INTEGER NOT NULL,
  use_kind TEXT NOT NULL, rent INTEGER NOT NULL, noise INTEGER NOT NULL,
  UNIQUE(level,bay)
);
CREATE TABLE IF NOT EXISTS households (
  id INTEGER PRIMARY KEY, home_id INTEGER REFERENCES spaces(id),
  balance INTEGER NOT NULL, expenses INTEGER NOT NULL
);
CREATE TABLE IF NOT EXISTS archetypes (
  id INTEGER PRIMARY KEY, role TEXT NOT NULL, agenda TEXT NOT NULL
);
CREATE TABLE IF NOT EXISTS people (
  id INTEGER PRIMARY KEY, name TEXT NOT NULL, birth_day INTEGER NOT NULL,
  household_id INTEGER REFERENCES households(id), archetype_id INTEGER REFERENCES archetypes(id),
  preferences TEXT NOT NULL, satisfaction INTEGER NOT NULL CHECK(satisfaction BETWEEN 0 AND 100),
  balance INTEGER NOT NULL
);
CREATE TABLE IF NOT EXISTS employment (
  person_id INTEGER PRIMARY KEY REFERENCES people(id), workplace_id INTEGER REFERENCES spaces(id),
  role TEXT NOT NULL, wage INTEGER NOT NULL, start_day INTEGER NOT NULL
);
CREATE TABLE IF NOT EXISTS relationships (
  a INTEGER NOT NULL REFERENCES people(id), b INTEGER NOT NULL REFERENCES people(id),
  kind TEXT NOT NULL, strength INTEGER NOT NULL, since_day INTEGER NOT NULL,
  PRIMARY KEY(a,b,kind), CHECK(a<>b)
);
CREATE TABLE IF NOT EXISTS memories (
  id INTEGER PRIMARY KEY, person_id INTEGER NOT NULL REFERENCES people(id),
  day INTEGER NOT NULL, importance INTEGER NOT NULL, topic TEXT NOT NULL,
  summary TEXT NOT NULL, last_recalled INTEGER
);
CREATE TABLE IF NOT EXISTS events (
  revision INTEGER PRIMARY KEY, day INTEGER NOT NULL, kind TEXT NOT NULL, detail TEXT NOT NULL
);

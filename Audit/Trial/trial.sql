-- The SQLite database that the findings use: sqlite3 trial.db < trial.sql
CREATE TABLE Item (Id INTEGER PRIMARY KEY, Name TEXT, Price DECIMAL(9,2), Day DATE, Parent INT);
INSERT INTO Item VALUES (1, 'Apple', 1.5, '2025-01-02', NULL), (2, 'pear, big', 2.25, '2025-02-03', 1),
  (3, NULL, 10, '2025-03-04', 2), (4, 'a/b c%é', 0, NULL, 3);

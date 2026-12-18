-- KAN-404: an older version loaded an empty project date as 0001-01-01 and wrote it back when the project was saved.
-- The app now reads 0001-01-01 as empty, so this cleanup is not needed for the app to work; it makes the data itself
-- right again (exports, other tools, a later database change).
--
-- Run once per database, after a backup. Safe to run again. Compatible with MySQL 8 and MariaDB 10.3.

SELECT Id, Code, StartDate, EndDate
FROM project
WHERE StartDate = '0001-01-01' OR EndDate = '0001-01-01';

UPDATE project SET EndDate = NULL WHERE EndDate = '0001-01-01';
UPDATE project SET StartDate = NULL WHERE StartDate = '0001-01-01';

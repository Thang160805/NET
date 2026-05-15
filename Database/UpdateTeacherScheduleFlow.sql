USE TTTA;
GO

IF COL_LENGTH('CourseScheduleGroups', 'TeacherId') IS NULL
BEGIN
    ALTER TABLE CourseScheduleGroups
    ADD TeacherId BIGINT NULL;
END
GO

IF NOT EXISTS (
    SELECT 1
    FROM sys.foreign_keys
    WHERE name = 'FK_CourseScheduleGroups_Teachers'
)
BEGIN
    ALTER TABLE CourseScheduleGroups
    ADD CONSTRAINT FK_CourseScheduleGroups_Teachers
        FOREIGN KEY (TeacherId) REFERENCES Teachers(Id);
END
GO

IF EXISTS (
    SELECT 1
    FROM sys.check_constraints
    WHERE name = 'CK_CourseRegistrations_Status'
)
BEGIN
    ALTER TABLE CourseRegistrations DROP CONSTRAINT CK_CourseRegistrations_Status;
END
GO

ALTER TABLE CourseRegistrations
ADD CONSTRAINT CK_CourseRegistrations_Status
    CHECK (Status IN ('Pending', 'Approved', 'Rejected', 'Cancelled'));
GO

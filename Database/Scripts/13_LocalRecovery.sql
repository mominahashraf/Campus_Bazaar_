USE [CampusBazaarDb];
GO
IF OBJECT_ID(N'dbo.ResourceRatings',N'U') IS NULL
BEGIN
    CREATE TABLE dbo.ResourceRatings (
        RatingId INT IDENTITY PRIMARY KEY, ResourceId INT NOT NULL, UserId INT NULL,
        ReviewerName NVARCHAR(120) NOT NULL, Rating INT NOT NULL CHECK(Rating BETWEEN 1 AND 5),
        Comment NVARCHAR(1000) NOT NULL, CreatedAt DATETIME2 NOT NULL DEFAULT SYSUTCDATETIME(),
        FOREIGN KEY(ResourceId) REFERENCES dbo.Resources(ResourceId),
        FOREIGN KEY(UserId) REFERENCES dbo.Users(UserId)
    );
END;
GO
IF OBJECT_ID(N'dbo.Announcements',N'U') IS NULL
BEGIN
    CREATE TABLE dbo.Announcements (
        AnnouncementId INT IDENTITY PRIMARY KEY, Title NVARCHAR(200) NOT NULL,
        Body NVARCHAR(MAX) NOT NULL, DepartmentId INT NULL, CreatedAt DATETIME2 NOT NULL DEFAULT SYSUTCDATETIME(),
        FOREIGN KEY(DepartmentId) REFERENCES dbo.Departments(DepartmentId)
    );
END;
GO

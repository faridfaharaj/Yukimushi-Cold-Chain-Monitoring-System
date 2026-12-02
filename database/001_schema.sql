USE Yukimushi;
GO

-- Organization
CREATE TABLE dbo.Organization (
    id                  INT IDENTITY(1,1) NOT NULL,
    name                NVARCHAR(256)     NOT NULL,
    planExpirationDate  DATETIME2(7)      NULL,
    CONSTRAINT PK_Organization PRIMARY KEY CLUSTERED (id)
);
GO

CREATE TABLE dbo.OrganizationMember (
    id              INT IDENTITY(1,1) NOT NULL,
    userId          NVARCHAR(450)     NOT NULL,
    organizationId  INT               NOT NULL,
    isOwner         BIT               NOT NULL
        CONSTRAINT DF_OrganizationMember_isOwner DEFAULT (0),
    CONSTRAINT PK_OrganizationMember PRIMARY KEY CLUSTERED (id),
    CONSTRAINT FK_OrganizationMember_AspNetUsers_userId
        FOREIGN KEY (userId) REFERENCES dbo.AspNetUsers (Id) ON DELETE CASCADE,
    CONSTRAINT FK_OrganizationMember_Organization_organizationId
        FOREIGN KEY (organizationId) REFERENCES dbo.Organization (id) ON DELETE CASCADE
);
GO

CREATE TABLE dbo.OrganizationGroup (
    id              INT IDENTITY(1,1) NOT NULL,
    name            NVARCHAR(256)     NOT NULL,
    organizationId  INT               NOT NULL,
    CONSTRAINT PK_OrganizationGroup PRIMARY KEY CLUSTERED (id),
    CONSTRAINT FK_OrganizationGroup_Organization_organizationId
        FOREIGN KEY (organizationId) REFERENCES dbo.Organization (id) ON DELETE CASCADE
);
GO

CREATE TABLE dbo.ApiKey (
    id              INT IDENTITY(1,1) NOT NULL,
    userId          NVARCHAR(450)     NOT NULL,
    organizationId  INT               NOT NULL,
    keyHash         NVARCHAR(128)     NOT NULL,
    CONSTRAINT PK_ApiKey PRIMARY KEY CLUSTERED (id),
    CONSTRAINT FK_ApiKey_AspNetUsers_userId
        FOREIGN KEY (userId) REFERENCES dbo.AspNetUsers (Id) ON DELETE CASCADE,
    CONSTRAINT FK_ApiKey_Organization_organizationId
        FOREIGN KEY (organizationId) REFERENCES dbo.Organization (id) ON DELETE NO ACTION
);
GO

-- Logger
CREATE TABLE dbo.Logger (
    id              INT IDENTITY(1,1) NOT NULL,
    organizationId  INT               NOT NULL,
    name            NVARCHAR(256)     NOT NULL,
    model           NVARCHAR(256)     NULL,
    CONSTRAINT PK_Logger PRIMARY KEY CLUSTERED (id),
    CONSTRAINT FK_Logger_Organization_organizationId
        FOREIGN KEY (organizationId) REFERENCES dbo.Organization (id) ON DELETE CASCADE
);
GO

CREATE TABLE dbo.LoggerGroup (
    id        INT IDENTITY(1,1) NOT NULL,
    groupId   INT               NOT NULL,
    loggerId  INT               NOT NULL,
    CONSTRAINT PK_LoggerGroup PRIMARY KEY CLUSTERED (id),
    CONSTRAINT FK_LoggerGroup_OrganizationGroup_groupId
        FOREIGN KEY (groupId) REFERENCES dbo.OrganizationGroup (id) ON DELETE CASCADE,
    CONSTRAINT FK_LoggerGroup_Logger_loggerId
        FOREIGN KEY (loggerId) REFERENCES dbo.Logger (id) ON DELETE NO ACTION
);
GO

-- Logger data
CREATE TABLE dbo.LoggerStateUpdate (
    id         INT IDENTITY(1,1) NOT NULL,
    loggerId   INT               NOT NULL,
    state      SMALLINT          NOT NULL,
    updatedAt  DATETIME2(7)      NOT NULL,
    CONSTRAINT PK_LoggerStateUpdate PRIMARY KEY CLUSTERED (id),
    CONSTRAINT FK_LoggerStateUpdate_Logger_loggerId
        FOREIGN KEY (loggerId) REFERENCES dbo.Logger (id) ON DELETE CASCADE
);
GO

CREATE TABLE dbo.LoggerReading (
    id               BIGINT IDENTITY(1,1) NOT NULL,
    loggerId         INT                  NOT NULL,
    recordedAt       DATETIME2(7)         NOT NULL,
    temperatureC     DECIMAL(5,2)         NULL,
    humidityPercent  DECIMAL(5,2)         NULL,
    lightLux         DECIMAL(10,2)        NULL,
    CONSTRAINT PK_LoggerReading PRIMARY KEY CLUSTERED (id),
    CONSTRAINT FK_LoggerReading_Logger_loggerId
        FOREIGN KEY (loggerId) REFERENCES dbo.Logger (id) ON DELETE CASCADE
);
GO

CREATE TABLE dbo.LoggerLocationUpdate (
    id          BIGINT IDENTITY(1,1) NOT NULL,
    loggerId    INT                  NOT NULL,
    recordedAt  DATETIME2(7)         NOT NULL,
    latitude    DECIMAL(9,6)         NOT NULL,
    longitude   DECIMAL(9,6)         NOT NULL,
    CONSTRAINT PK_LoggerLocationUpdate PRIMARY KEY CLUSTERED (id),
    CONSTRAINT FK_LoggerLocationUpdate_Logger_loggerId
        FOREIGN KEY (loggerId) REFERENCES dbo.Logger (id) ON DELETE CASCADE,
    CONSTRAINT CK_LoggerLocationUpdate_latitude  CHECK (latitude  BETWEEN -90 AND 90),
    CONSTRAINT CK_LoggerLocationUpdate_longitude CHECK (longitude BETWEEN -180 AND 180)
);
GO

-- Final shape: kind / recordedAt / state (BIT). No "event" column.
CREATE TABLE dbo.LoggerEvent (
    id          INT IDENTITY(1,1) NOT NULL,
    loggerId    INT               NOT NULL,
    kind        NVARCHAR(64)      NOT NULL,
    recordedAt  DATETIME2(7)      NOT NULL,
    state       BIT               NOT NULL,
    CONSTRAINT PK_LoggerEvent PRIMARY KEY CLUSTERED (id),
    CONSTRAINT FK_LoggerEvent_Logger_loggerId
        FOREIGN KEY (loggerId) REFERENCES dbo.Logger (id) ON DELETE CASCADE
);
GO

CREATE TABLE dbo.LoggerThreshold (
    id        INT IDENTITY(1,1) NOT NULL,
    loggerId  INT               NOT NULL,
    kind      NVARCHAR(32)      NOT NULL,
    minValue  DECIMAL(10,2)     NULL,
    maxValue  DECIMAL(10,2)     NULL,
    CONSTRAINT PK_LoggerThreshold PRIMARY KEY CLUSTERED (id),
    CONSTRAINT FK_LoggerThreshold_Logger_loggerId
        FOREIGN KEY (loggerId) REFERENCES dbo.Logger (id) ON DELETE CASCADE,
    CONSTRAINT CK_LoggerThreshold_kind CHECK (kind IN ('temperature', 'humidity', 'light'))
);
GO

CREATE TABLE dbo.LoggerAlert (
    id         INT IDENTITY(1,1) NOT NULL,
    loggerId   INT               NOT NULL,
    kind       NVARCHAR(32)      NOT NULL,
    message    NVARCHAR(512)     NOT NULL,
    value      DECIMAL(10,2)     NULL,
    startedAt  DATETIME2(7)      NOT NULL,
    resolvedAt DATETIME2(7)      NULL,
    emailedAt  DATETIME2(7)      NULL,
    CONSTRAINT PK_LoggerAlert PRIMARY KEY CLUSTERED (id),
    CONSTRAINT FK_LoggerAlert_Logger_loggerId
        FOREIGN KEY (loggerId) REFERENCES dbo.Logger (id) ON DELETE CASCADE
);
GO

-- Indexes
CREATE UNIQUE INDEX IX_OrganizationMember_userId_organizationId ON dbo.OrganizationMember (userId, organizationId);
CREATE INDEX IX_OrganizationMember_organizationId ON dbo.OrganizationMember (organizationId);
CREATE UNIQUE INDEX IX_OrganizationGroup_organizationId_name ON dbo.OrganizationGroup (organizationId, name);
CREATE UNIQUE INDEX IX_LoggerGroup_groupId_loggerId ON dbo.LoggerGroup (groupId, loggerId);
CREATE INDEX IX_LoggerGroup_loggerId_groupId ON dbo.LoggerGroup (loggerId, groupId);
CREATE INDEX IX_Logger_organizationId ON dbo.Logger (organizationId);
CREATE UNIQUE INDEX IX_ApiKey_keyHash ON dbo.ApiKey (keyHash);
CREATE INDEX IX_ApiKey_userId ON dbo.ApiKey (userId);
CREATE INDEX IX_ApiKey_organizationId ON dbo.ApiKey (organizationId);
CREATE INDEX IX_LoggerReading_loggerId_recordedAt ON dbo.LoggerReading (loggerId, recordedAt DESC);
CREATE INDEX IX_LoggerLocationUpdate_loggerId_recordedAt ON dbo.LoggerLocationUpdate (loggerId, recordedAt DESC);
CREATE INDEX IX_LoggerStateUpdate_loggerId_updatedAt ON dbo.LoggerStateUpdate (loggerId, updatedAt DESC);
CREATE INDEX IX_LoggerEvent_loggerId_recordedAt ON dbo.LoggerEvent (loggerId, recordedAt DESC);
CREATE INDEX IX_LoggerEvent_loggerId_kind_recordedAt ON dbo.LoggerEvent (loggerId, kind, recordedAt DESC);
CREATE UNIQUE INDEX IX_LoggerThreshold_loggerId_kind ON dbo.LoggerThreshold (loggerId, kind);
CREATE INDEX IX_LoggerAlert_loggerId_kind_resolvedAt ON dbo.LoggerAlert (loggerId, kind, resolvedAt);
GO

/* AdviseCare existing-database compatibility migration.
   Adds AI, case-severity, data-summary, meet-up and take-on request schema used by the current API.
   Safe to re-run. Apply to an existing AdviseCareDB before deploying the AI API.
   This script does not reset or delete application data. */

USE [AdviseCareDB];
GO

IF COL_LENGTH(N'dbo.ACCOUNTS', N'isSystem') IS NULL
BEGIN
    ALTER TABLE [dbo].[ACCOUNTS]
        ADD [isSystem] BIT NOT NULL
            CONSTRAINT [DF_ACCOUNTS_isSystem] DEFAULT 0;
END
GO

IF COL_LENGTH(N'dbo.SUPPORTCATEGORIES', N'isAiEligible') IS NULL
BEGIN
    ALTER TABLE [dbo].[SUPPORTCATEGORIES]
        ADD [isAiEligible] BIT NOT NULL
            CONSTRAINT [DF_SUPPORTCATEGORIES_isAiEligible] DEFAULT 0;
END
GO

IF COL_LENGTH(N'dbo.CASES', N'aiReturnedAt') IS NULL
BEGIN
    ALTER TABLE [dbo].[CASES] ADD [aiReturnedAt] DATETIME2(3) NULL;
END
GO

IF COL_LENGTH(N'dbo.CASES', N'severity') IS NULL
BEGIN
    ALTER TABLE [dbo].[CASES] ADD [severity] NVARCHAR(30) NULL;
END
GO

IF OBJECT_ID(N'dbo.CK_CASES_severity', N'C') IS NULL
BEGIN
    ALTER TABLE [dbo].[CASES]
        ADD CONSTRAINT [CK_CASES_severity]
        CHECK ([severity] IS NULL OR [severity] IN (N'low', N'moderate', N'high', N'critical'));
END
GO

IF COL_LENGTH(N'dbo.DATAATTRIBUTES', N'summaryMethod') IS NULL
BEGIN
    ALTER TABLE [dbo].[DATAATTRIBUTES] ADD [summaryMethod] NVARCHAR(30) NULL;
END
GO

IF OBJECT_ID(N'dbo.CK_DATAATTRIBUTES_summaryMethod', N'C') IS NULL
BEGIN
    ALTER TABLE [dbo].[DATAATTRIBUTES]
        ADD CONSTRAINT [CK_DATAATTRIBUTES_summaryMethod]
        CHECK ([summaryMethod] IS NULL OR ([summaryMethod] IN (N'sum', N'average') AND [isSubjectSpecific] = 1 AND [dataType] = N'numeric'));
END
GO

IF OBJECT_ID(N'dbo.MEETUPREQUESTS', N'U') IS NULL
BEGIN
    CREATE TABLE [dbo].[MEETUPREQUESTS] (
        [meetupRequestId] UNIQUEIDENTIFIER NOT NULL CONSTRAINT [DF_MEETUPREQUESTS_meetupRequestId] DEFAULT NEWSEQUENTIALID(),
        [advisorId] UNIQUEIDENTIFIER NOT NULL,
        [caseId] UNIQUEIDENTIFIER NOT NULL,
        [proposedBy] UNIQUEIDENTIFIER NOT NULL,
        [requestedBy] UNIQUEIDENTIFIER NOT NULL,
        [respondedBy] UNIQUEIDENTIFIER NULL,
        [declineReason] NVARCHAR(1000) NULL,
        [location] NVARCHAR(200) NOT NULL,
        [reason] NVARCHAR(1000) NOT NULL,
        [room] NVARCHAR(50) NULL,
        [durationMinutes] INT NOT NULL,
        [rescheduleCount] INT NOT NULL CONSTRAINT [DF_MEETUPREQUESTS_rescheduleCount] DEFAULT 0,
        [createdAt] DATETIME2(3) NOT NULL CONSTRAINT [DF_MEETUPREQUESTS_createdAt] DEFAULT SYSUTCDATETIME(),
        [proposedStartAt] DATETIME2(3) NOT NULL,
        [respondedAt] DATETIME2(3) NULL,
        [updatedAt] DATETIME2(3) NULL,
        [status] NVARCHAR(30) NOT NULL CONSTRAINT [DF_MEETUPREQUESTS_status] DEFAULT N'pending',
        CONSTRAINT [PK_MEETUPREQUESTS] PRIMARY KEY ([meetupRequestId]),
        CONSTRAINT [FK_MEETUPREQUESTS_advisorId] FOREIGN KEY ([advisorId]) REFERENCES [dbo].[ACCOUNTS]([accountId]),
        CONSTRAINT [FK_MEETUPREQUESTS_caseId] FOREIGN KEY ([caseId]) REFERENCES [dbo].[CASES]([caseId]),
        CONSTRAINT [FK_MEETUPREQUESTS_proposedBy] FOREIGN KEY ([proposedBy]) REFERENCES [dbo].[ACCOUNTS]([accountId]),
        CONSTRAINT [FK_MEETUPREQUESTS_requestedBy] FOREIGN KEY ([requestedBy]) REFERENCES [dbo].[ACCOUNTS]([accountId]),
        CONSTRAINT [FK_MEETUPREQUESTS_respondedBy] FOREIGN KEY ([respondedBy]) REFERENCES [dbo].[ACCOUNTS]([accountId]),
        CONSTRAINT [CK_MEETUPREQUESTS_status] CHECK ([status] IN (N'pending', N'accepted', N'declined', N'cancelled')),
        CONSTRAINT [CK_MEETUPREQUESTS_durationMinutes] CHECK ([durationMinutes] BETWEEN 15 AND 270 AND [durationMinutes] % 15 = 0),
        CONSTRAINT [CK_MEETUPREQUESTS_rescheduleCount] CHECK ([rescheduleCount] >= 0),
        CONSTRAINT [CK_MEETUPREQUESTS_declineReason] CHECK ([status] <> N'declined' OR [declineReason] IS NOT NULL),
        CONSTRAINT [CK_MEETUPREQUESTS_reason] CHECK (LEN(LTRIM(RTRIM([reason]))) >= 1),
        CONSTRAINT [CK_MEETUPREQUESTS_location] CHECK (LEN(LTRIM(RTRIM([location]))) >= 1)
    );
END
GO

IF NOT EXISTS (SELECT 1 FROM sys.indexes WHERE [name] = N'UX_MEETUPREQUESTS_caseId_pending' AND [object_id] = OBJECT_ID(N'dbo.MEETUPREQUESTS'))
    EXEC(N'CREATE UNIQUE INDEX [UX_MEETUPREQUESTS_caseId_pending]
        ON [dbo].[MEETUPREQUESTS] ([caseId]) WHERE [status] = N''pending'';');
GO

IF NOT EXISTS (SELECT 1 FROM sys.indexes WHERE [name] = N'IX_MEETUPREQUESTS_advisorId_proposedStartAt' AND [object_id] = OBJECT_ID(N'dbo.MEETUPREQUESTS'))
    EXEC(N'CREATE INDEX [IX_MEETUPREQUESTS_advisorId_proposedStartAt]
        ON [dbo].[MEETUPREQUESTS] ([advisorId], [proposedStartAt]);');
GO

IF OBJECT_ID(N'dbo.MEETUPSCHEDULES', N'U') IS NULL
BEGIN
    CREATE TABLE [dbo].[MEETUPSCHEDULES] (
        [meetupScheduleId] UNIQUEIDENTIFIER NOT NULL CONSTRAINT [DF_MEETUPSCHEDULES_meetupScheduleId] DEFAULT NEWSEQUENTIALID(),
        [cancelledBy] UNIQUEIDENTIFIER NULL,
        [meetupRequestId] UNIQUEIDENTIFIER NOT NULL,
        [cancelReason] NVARCHAR(1000) NULL,
        [location] NVARCHAR(200) NOT NULL,
        [room] NVARCHAR(50) NULL,
        [durationMinutes] INT NOT NULL,
        [cancelledAt] DATETIME2(3) NULL,
        [createdAt] DATETIME2(3) NOT NULL CONSTRAINT [DF_MEETUPSCHEDULES_createdAt] DEFAULT SYSUTCDATETIME(),
        [scheduledStartAt] DATETIME2(3) NOT NULL,
        [status] NVARCHAR(30) NOT NULL CONSTRAINT [DF_MEETUPSCHEDULES_status] DEFAULT N'scheduled',
        CONSTRAINT [PK_MEETUPSCHEDULES] PRIMARY KEY ([meetupScheduleId]),
        CONSTRAINT [FK_MEETUPSCHEDULES_cancelledBy] FOREIGN KEY ([cancelledBy]) REFERENCES [dbo].[ACCOUNTS]([accountId]),
        CONSTRAINT [FK_MEETUPSCHEDULES_meetupRequestId] FOREIGN KEY ([meetupRequestId]) REFERENCES [dbo].[MEETUPREQUESTS]([meetupRequestId]),
        CONSTRAINT [UQ_MEETUPSCHEDULES_meetupRequestId] UNIQUE ([meetupRequestId]),
        CONSTRAINT [CK_MEETUPSCHEDULES_status] CHECK ([status] IN (N'scheduled', N'completed', N'missed', N'cancelled')),
        CONSTRAINT [CK_MEETUPSCHEDULES_durationMinutes] CHECK ([durationMinutes] BETWEEN 15 AND 270 AND [durationMinutes] % 15 = 0),
        CONSTRAINT [CK_MEETUPSCHEDULES_cancelReason] CHECK ([status] <> N'cancelled' OR [cancelReason] IS NOT NULL)
    );
END
GO

IF NOT EXISTS (SELECT 1 FROM sys.indexes WHERE [name] = N'IX_MEETUPSCHEDULES_scheduledStartAt' AND [object_id] = OBJECT_ID(N'dbo.MEETUPSCHEDULES'))
    EXEC(N'CREATE INDEX [IX_MEETUPSCHEDULES_scheduledStartAt]
        ON [dbo].[MEETUPSCHEDULES] ([scheduledStartAt]);');
GO

IF OBJECT_ID(N'dbo.TAKEONREQUESTS', N'U') IS NULL
BEGIN
    CREATE TABLE [dbo].[TAKEONREQUESTS] (
        [takeOnRequestId] UNIQUEIDENTIFIER NOT NULL CONSTRAINT [DF_TAKEONREQUESTS_takeOnRequestId] DEFAULT NEWSEQUENTIALID(),
        [advisorId] UNIQUEIDENTIFIER NOT NULL,
        [caseId] UNIQUEIDENTIFIER NULL,
        [decidedBy] UNIQUEIDENTIFIER NULL,
        [indicatorFlagId] UNIQUEIDENTIFIER NULL,
        [declineReason] NVARCHAR(1000) NULL,
        [note] NVARCHAR(1000) NULL,
        [createdAt] DATETIME2(3) NOT NULL CONSTRAINT [DF_TAKEONREQUESTS_createdAt] DEFAULT SYSUTCDATETIME(),
        [decidedAt] DATETIME2(3) NULL,
        [status] NVARCHAR(30) NOT NULL CONSTRAINT [DF_TAKEONREQUESTS_status] DEFAULT N'pending',
        CONSTRAINT [PK_TAKEONREQUESTS] PRIMARY KEY ([takeOnRequestId]),
        CONSTRAINT [FK_TAKEONREQUESTS_advisorId] FOREIGN KEY ([advisorId]) REFERENCES [dbo].[ACCOUNTS]([accountId]),
        CONSTRAINT [FK_TAKEONREQUESTS_caseId] FOREIGN KEY ([caseId]) REFERENCES [dbo].[CASES]([caseId]),
        CONSTRAINT [FK_TAKEONREQUESTS_decidedBy] FOREIGN KEY ([decidedBy]) REFERENCES [dbo].[ACCOUNTS]([accountId]),
        CONSTRAINT [FK_TAKEONREQUESTS_indicatorFlagId] FOREIGN KEY ([indicatorFlagId]) REFERENCES [dbo].[INDICATORFLAGS]([indicatorFlagId]),
        CONSTRAINT [CK_TAKEONREQUESTS_target] CHECK (([caseId] IS NULL AND [indicatorFlagId] IS NOT NULL) OR ([caseId] IS NOT NULL AND [indicatorFlagId] IS NULL)),
        CONSTRAINT [CK_TAKEONREQUESTS_status] CHECK ([status] IN (N'pending', N'approved', N'declined', N'withdrawn', N'cancelled')),
        CONSTRAINT [CK_TAKEONREQUESTS_declineReason] CHECK ([status] <> N'declined' OR [declineReason] IS NOT NULL)
    );
END
GO

IF NOT EXISTS (SELECT 1 FROM sys.indexes WHERE [name] = N'UX_TAKEONREQUESTS_advisor_case_pending' AND [object_id] = OBJECT_ID(N'dbo.TAKEONREQUESTS'))
    EXEC(N'CREATE UNIQUE INDEX [UX_TAKEONREQUESTS_advisor_case_pending]
        ON [dbo].[TAKEONREQUESTS] ([advisorId], [caseId]) WHERE [status] = N''pending'' AND [caseId] IS NOT NULL;');
GO

IF NOT EXISTS (SELECT 1 FROM sys.indexes WHERE [name] = N'UX_TAKEONREQUESTS_advisor_flag_pending' AND [object_id] = OBJECT_ID(N'dbo.TAKEONREQUESTS'))
    EXEC(N'CREATE UNIQUE INDEX [UX_TAKEONREQUESTS_advisor_flag_pending]
        ON [dbo].[TAKEONREQUESTS] ([advisorId], [indicatorFlagId]) WHERE [status] = N''pending'' AND [indicatorFlagId] IS NOT NULL;');
GO

IF COL_LENGTH(N'dbo.CASEMESSAGES', N'origin') IS NULL
BEGIN
    ALTER TABLE [dbo].[CASEMESSAGES]
        ADD [origin] NVARCHAR(30) NOT NULL
            CONSTRAINT [DF_CASEMESSAGES_origin] DEFAULT N'human';
END
GO

IF OBJECT_ID(N'dbo.CK_CASEMESSAGES_origin', N'C') IS NULL
BEGIN
    ALTER TABLE [dbo].[CASEMESSAGES]
        ADD CONSTRAINT [CK_CASEMESSAGES_origin]
        CHECK ([origin] IN (N'human', N'aiAssisted', N'ai'));
END
GO

IF OBJECT_ID(N'dbo.AIREQUESTS', N'U') IS NULL
BEGIN
    CREATE TABLE [dbo].[AIREQUESTS] (
        [aiRequestId] UNIQUEIDENTIFIER NOT NULL CONSTRAINT [DF_AIREQUESTS_aiRequestId] DEFAULT NEWSEQUENTIALID(),
        [caseId] UNIQUEIDENTIFIER NOT NULL,
        [caseMessageId] UNIQUEIDENTIFIER NULL,
        [requestedBy] UNIQUEIDENTIFIER NOT NULL,
        [errorMessage] NVARCHAR(2000) NULL,
        [model] NVARCHAR(100) NOT NULL,
        [createdAt] DATETIME2(3) NOT NULL CONSTRAINT [DF_AIREQUESTS_createdAt] DEFAULT SYSUTCDATETIME(),
        [inputTokenCount] INT NOT NULL CONSTRAINT [DF_AIREQUESTS_inputTokenCount] DEFAULT 0,
        [outputTokenCount] INT NOT NULL CONSTRAINT [DF_AIREQUESTS_outputTokenCount] DEFAULT 0,
        [purpose] NVARCHAR(30) NOT NULL,
        [status] NVARCHAR(30) NOT NULL,
        CONSTRAINT [PK_AIREQUESTS] PRIMARY KEY ([aiRequestId]),
        CONSTRAINT [FK_AIREQUESTS_caseId] FOREIGN KEY ([caseId]) REFERENCES [dbo].[CASES]([caseId]),
        CONSTRAINT [FK_AIREQUESTS_caseMessageId] FOREIGN KEY ([caseMessageId]) REFERENCES [dbo].[CASEMESSAGES]([caseMessageId]),
        CONSTRAINT [FK_AIREQUESTS_requestedBy] FOREIGN KEY ([requestedBy]) REFERENCES [dbo].[ACCOUNTS]([accountId]),
        CONSTRAINT [CK_AIREQUESTS_purpose] CHECK ([purpose] IN (N'replySuggestion', N'threadSummary', N'aiReply')),
        CONSTRAINT [CK_AIREQUESTS_status] CHECK ([status] IN (N'pending', N'succeeded', N'failed', N'blocked')),
        CONSTRAINT [CK_AIREQUESTS_tokenCounts] CHECK ([inputTokenCount] >= 0 AND [outputTokenCount] >= 0)
    );
END
GO

IF NOT EXISTS (SELECT 1 FROM sys.indexes WHERE [name] = N'IX_AIREQUESTS_createdAt_status' AND [object_id] = OBJECT_ID(N'dbo.AIREQUESTS'))
    EXEC(N'CREATE INDEX [IX_AIREQUESTS_createdAt_status] ON [dbo].[AIREQUESTS] ([createdAt], [status]);');
GO

IF NOT EXISTS (SELECT 1 FROM sys.indexes WHERE [name] = N'IX_AIREQUESTS_caseId_createdAt' AND [object_id] = OBJECT_ID(N'dbo.AIREQUESTS'))
    EXEC(N'CREATE INDEX [IX_AIREQUESTS_caseId_createdAt] ON [dbo].[AIREQUESTS] ([caseId], [createdAt]);');
GO

IF NOT EXISTS (SELECT 1 FROM [dbo].[ACCOUNTS] WHERE [accountId] = N'00000000-0000-0000-0000-0000000000A1')
BEGIN
    INSERT INTO [dbo].[ACCOUNTS]
        ([accountId], [email], [fullName], [userName], [createdAt], [linkStatus], [preferredLanguage], [status], [isSystem])
    VALUES
        (N'00000000-0000-0000-0000-0000000000A1', N'ai@advisecare.invalid', N'AdviseCare AI',
         N'advisecare-ai', SYSUTCDATETIME(), N'notLinked', N'en', N'active', 1);
END
ELSE
BEGIN
    UPDATE [dbo].[ACCOUNTS] SET [isSystem] = 1
    WHERE [accountId] = N'00000000-0000-0000-0000-0000000000A1';
END
GO

UPDATE [dbo].[SUPPORTCATEGORIES]
SET [isAiEligible] = 1
WHERE [supportCategoryId] IN (
    N'AF347586-939E-5F8D-A18B-81D163777536',
    N'F6423B2F-DFDE-52BF-93EE-4A16B7544CE6',
    N'FDD156EB-5B67-5C5B-8E4E-D8F7FE0CE031'
);
GO

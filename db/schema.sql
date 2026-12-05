IF OBJECT_ID(N'[__EFMigrationsHistory]') IS NULL
BEGIN
    CREATE TABLE [__EFMigrationsHistory] (
        [MigrationId] nvarchar(150) NOT NULL,
        [ProductVersion] nvarchar(32) NOT NULL,
        CONSTRAINT [PK___EFMigrationsHistory] PRIMARY KEY ([MigrationId])
    );
END;
GO

BEGIN TRANSACTION;
IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261027120802_InitialIdentityAndAudit'
)
BEGIN
    CREATE TABLE [email_outbox] (
        [Id] int NOT NULL IDENTITY,
        [ToAddress] nvarchar(256) NOT NULL,
        [Subject] nvarchar(256) NOT NULL,
        [Body] nvarchar(max) NOT NULL,
        [Status] nvarchar(20) NOT NULL,
        [Attempts] int NOT NULL,
        [LastError] nvarchar(2000) NULL,
        [CreatedAt] datetime2 NOT NULL,
        [SentAt] datetime2 NULL,
        CONSTRAINT [PK_email_outbox] PRIMARY KEY ([Id])
    );
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261027120802_InitialIdentityAndAudit'
)
BEGIN
    CREATE TABLE [roles] (
        [Id] int NOT NULL IDENTITY,
        [Name] nvarchar(256) NULL,
        [NormalizedName] nvarchar(256) NULL,
        [ConcurrencyStamp] nvarchar(max) NULL,
        CONSTRAINT [PK_roles] PRIMARY KEY ([Id])
    );
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261027120802_InitialIdentityAndAudit'
)
BEGIN
    CREATE TABLE [users] (
        [Id] int NOT NULL IDENTITY,
        [Name] nvarchar(150) NOT NULL,
        [Department] nvarchar(100) NOT NULL,
        [IsActive] bit NOT NULL,
        [MustChangePassword] bit NOT NULL,
        [CreatedAt] datetime2 NOT NULL,
        [LastLoginAt] datetime2 NULL,
        [UserName] nvarchar(256) NULL,
        [NormalizedUserName] nvarchar(256) NULL,
        [Email] nvarchar(256) NULL,
        [NormalizedEmail] nvarchar(256) NULL,
        [EmailConfirmed] bit NOT NULL,
        [PasswordHash] nvarchar(max) NULL,
        [SecurityStamp] nvarchar(max) NULL,
        [ConcurrencyStamp] nvarchar(max) NULL,
        [PhoneNumber] nvarchar(max) NULL,
        [PhoneNumberConfirmed] bit NOT NULL,
        [TwoFactorEnabled] bit NOT NULL,
        [LockoutEnd] datetimeoffset NULL,
        [LockoutEnabled] bit NOT NULL,
        [AccessFailedCount] int NOT NULL,
        CONSTRAINT [PK_users] PRIMARY KEY ([Id])
    );
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261027120802_InitialIdentityAndAudit'
)
BEGIN
    CREATE TABLE [role_claims] (
        [Id] int NOT NULL IDENTITY,
        [RoleId] int NOT NULL,
        [ClaimType] nvarchar(max) NULL,
        [ClaimValue] nvarchar(max) NULL,
        CONSTRAINT [PK_role_claims] PRIMARY KEY ([Id]),
        CONSTRAINT [FK_role_claims_roles_RoleId] FOREIGN KEY ([RoleId]) REFERENCES [roles] ([Id]) ON DELETE CASCADE
    );
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261027120802_InitialIdentityAndAudit'
)
BEGIN
    CREATE TABLE [audit_logs] (
        [Id] int NOT NULL IDENTITY,
        [UserId] int NULL,
        [Action] nvarchar(100) NOT NULL,
        [Entity] nvarchar(100) NOT NULL,
        [EntityId] nvarchar(100) NULL,
        [Details] nvarchar(max) NULL,
        [IpAddress] nvarchar(45) NULL,
        [CreatedAt] datetime2 NOT NULL,
        CONSTRAINT [PK_audit_logs] PRIMARY KEY ([Id]),
        CONSTRAINT [FK_audit_logs_users_UserId] FOREIGN KEY ([UserId]) REFERENCES [users] ([Id]) ON DELETE SET NULL
    );
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261027120802_InitialIdentityAndAudit'
)
BEGIN
    CREATE TABLE [notifications] (
        [Id] int NOT NULL IDENTITY,
        [UserId] int NOT NULL,
        [Type] nvarchar(50) NOT NULL,
        [Title] nvarchar(200) NOT NULL,
        [Body] nvarchar(1000) NOT NULL,
        [Link] nvarchar(500) NULL,
        [IsRead] bit NOT NULL,
        [CreatedAt] datetime2 NOT NULL,
        CONSTRAINT [PK_notifications] PRIMARY KEY ([Id]),
        CONSTRAINT [FK_notifications_users_UserId] FOREIGN KEY ([UserId]) REFERENCES [users] ([Id]) ON DELETE CASCADE
    );
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261027120802_InitialIdentityAndAudit'
)
BEGIN
    CREATE TABLE [user_claims] (
        [Id] int NOT NULL IDENTITY,
        [UserId] int NOT NULL,
        [ClaimType] nvarchar(max) NULL,
        [ClaimValue] nvarchar(max) NULL,
        CONSTRAINT [PK_user_claims] PRIMARY KEY ([Id]),
        CONSTRAINT [FK_user_claims_users_UserId] FOREIGN KEY ([UserId]) REFERENCES [users] ([Id]) ON DELETE CASCADE
    );
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261027120802_InitialIdentityAndAudit'
)
BEGIN
    CREATE TABLE [user_logins] (
        [LoginProvider] nvarchar(450) NOT NULL,
        [ProviderKey] nvarchar(450) NOT NULL,
        [ProviderDisplayName] nvarchar(max) NULL,
        [UserId] int NOT NULL,
        CONSTRAINT [PK_user_logins] PRIMARY KEY ([LoginProvider], [ProviderKey]),
        CONSTRAINT [FK_user_logins_users_UserId] FOREIGN KEY ([UserId]) REFERENCES [users] ([Id]) ON DELETE CASCADE
    );
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261027120802_InitialIdentityAndAudit'
)
BEGIN
    CREATE TABLE [user_roles] (
        [UserId] int NOT NULL,
        [RoleId] int NOT NULL,
        CONSTRAINT [PK_user_roles] PRIMARY KEY ([UserId], [RoleId]),
        CONSTRAINT [FK_user_roles_roles_RoleId] FOREIGN KEY ([RoleId]) REFERENCES [roles] ([Id]) ON DELETE CASCADE,
        CONSTRAINT [FK_user_roles_users_UserId] FOREIGN KEY ([UserId]) REFERENCES [users] ([Id]) ON DELETE CASCADE
    );
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261027120802_InitialIdentityAndAudit'
)
BEGIN
    CREATE TABLE [user_tokens] (
        [UserId] int NOT NULL,
        [LoginProvider] nvarchar(450) NOT NULL,
        [Name] nvarchar(450) NOT NULL,
        [Value] nvarchar(max) NULL,
        CONSTRAINT [PK_user_tokens] PRIMARY KEY ([UserId], [LoginProvider], [Name]),
        CONSTRAINT [FK_user_tokens_users_UserId] FOREIGN KEY ([UserId]) REFERENCES [users] ([Id]) ON DELETE CASCADE
    );
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261027120802_InitialIdentityAndAudit'
)
BEGIN
    CREATE INDEX [IX_audit_logs_CreatedAt] ON [audit_logs] ([CreatedAt]);
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261027120802_InitialIdentityAndAudit'
)
BEGIN
    CREATE INDEX [IX_audit_logs_Entity_EntityId] ON [audit_logs] ([Entity], [EntityId]);
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261027120802_InitialIdentityAndAudit'
)
BEGIN
    CREATE INDEX [IX_audit_logs_UserId] ON [audit_logs] ([UserId]);
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261027120802_InitialIdentityAndAudit'
)
BEGIN
    CREATE INDEX [IX_email_outbox_CreatedAt] ON [email_outbox] ([CreatedAt]);
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261027120802_InitialIdentityAndAudit'
)
BEGIN
    CREATE INDEX [IX_email_outbox_Status] ON [email_outbox] ([Status]);
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261027120802_InitialIdentityAndAudit'
)
BEGIN
    CREATE INDEX [IX_notifications_UserId_IsRead] ON [notifications] ([UserId], [IsRead]);
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261027120802_InitialIdentityAndAudit'
)
BEGIN
    CREATE INDEX [IX_role_claims_RoleId] ON [role_claims] ([RoleId]);
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261027120802_InitialIdentityAndAudit'
)
BEGIN
    EXEC(N'CREATE UNIQUE INDEX [RoleNameIndex] ON [roles] ([NormalizedName]) WHERE [NormalizedName] IS NOT NULL');
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261027120802_InitialIdentityAndAudit'
)
BEGIN
    CREATE INDEX [IX_user_claims_UserId] ON [user_claims] ([UserId]);
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261027120802_InitialIdentityAndAudit'
)
BEGIN
    CREATE INDEX [IX_user_logins_UserId] ON [user_logins] ([UserId]);
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261027120802_InitialIdentityAndAudit'
)
BEGIN
    CREATE INDEX [IX_user_roles_RoleId] ON [user_roles] ([RoleId]);
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261027120802_InitialIdentityAndAudit'
)
BEGIN
    CREATE INDEX [EmailIndex] ON [users] ([NormalizedEmail]);
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261027120802_InitialIdentityAndAudit'
)
BEGIN
    EXEC(N'CREATE UNIQUE INDEX [IX_users_Email] ON [users] ([Email]) WHERE [Email] IS NOT NULL');
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261027120802_InitialIdentityAndAudit'
)
BEGIN
    EXEC(N'CREATE UNIQUE INDEX [UserNameIndex] ON [users] ([NormalizedUserName]) WHERE [NormalizedUserName] IS NOT NULL');
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261027120802_InitialIdentityAndAudit'
)
BEGIN
    INSERT INTO [__EFMigrationsHistory] ([MigrationId], [ProductVersion])
    VALUES (N'20261027120802_InitialIdentityAndAudit', N'10.0.14');
END;

COMMIT;
GO

BEGIN TRANSACTION;
IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261101105852_AddClientsAndProjects'
)
BEGIN
    CREATE TABLE [clients] (
        [Id] int NOT NULL IDENTITY,
        [Name] nvarchar(200) NOT NULL,
        [ContactPerson] nvarchar(150) NULL,
        [Email] nvarchar(256) NULL,
        [Phone] nvarchar(50) NULL,
        [Notes] nvarchar(max) NULL,
        [IsActive] bit NOT NULL,
        [CreatedAt] datetime2 NOT NULL,
        [UpdatedAt] datetime2 NOT NULL,
        [RowVersion] rowversion NOT NULL,
        CONSTRAINT [PK_clients] PRIMARY KEY ([Id])
    );
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261101105852_AddClientsAndProjects'
)
BEGIN
    CREATE TABLE [project_roles] (
        [Id] int NOT NULL IDENTITY,
        [Name] nvarchar(100) NOT NULL,
        [IsActive] bit NOT NULL,
        CONSTRAINT [PK_project_roles] PRIMARY KEY ([Id])
    );
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261101105852_AddClientsAndProjects'
)
BEGIN
    CREATE TABLE [projects] (
        [Id] int NOT NULL IDENTITY,
        [Code] nvarchar(50) NOT NULL,
        [Name] nvarchar(200) NOT NULL,
        [Description] nvarchar(max) NULL,
        [LeadId] int NOT NULL,
        [Status] int NOT NULL,
        [Priority] int NOT NULL,
        [ProgressMode] int NOT NULL,
        [ProgressPercent] int NOT NULL,
        [StartDate] date NOT NULL,
        [PlannedEndDate] date NOT NULL,
        [ActualEndDate] date NULL,
        [IsArchived] bit NOT NULL,
        [CreatedById] int NOT NULL,
        [CreatedAt] datetime2 NOT NULL,
        [UpdatedAt] datetime2 NOT NULL,
        [RowVersion] rowversion NOT NULL,
        CONSTRAINT [PK_projects] PRIMARY KEY ([Id]),
        CONSTRAINT [CK_projects_actual_end] CHECK ([ActualEndDate] IS NULL OR [ActualEndDate] >= [StartDate]),
        CONSTRAINT [CK_projects_planned_end] CHECK ([PlannedEndDate] >= [StartDate]),
        CONSTRAINT [CK_projects_progress] CHECK ([ProgressPercent] >= 0 AND [ProgressPercent] <= 100),
        CONSTRAINT [FK_projects_users_CreatedById] FOREIGN KEY ([CreatedById]) REFERENCES [users] ([Id]) ON DELETE NO ACTION,
        CONSTRAINT [FK_projects_users_LeadId] FOREIGN KEY ([LeadId]) REFERENCES [users] ([Id]) ON DELETE NO ACTION
    );
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261101105852_AddClientsAndProjects'
)
BEGIN
    CREATE TABLE [project_clients] (
        [ProjectId] int NOT NULL,
        [ClientId] int NOT NULL,
        [CreatedAt] datetime2 NOT NULL,
        CONSTRAINT [PK_project_clients] PRIMARY KEY ([ProjectId], [ClientId]),
        CONSTRAINT [FK_project_clients_clients_ClientId] FOREIGN KEY ([ClientId]) REFERENCES [clients] ([Id]) ON DELETE NO ACTION,
        CONSTRAINT [FK_project_clients_projects_ProjectId] FOREIGN KEY ([ProjectId]) REFERENCES [projects] ([Id]) ON DELETE NO ACTION
    );
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261101105852_AddClientsAndProjects'
)
BEGIN
    CREATE INDEX [IX_clients_IsActive] ON [clients] ([IsActive]);
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261101105852_AddClientsAndProjects'
)
BEGIN
    CREATE UNIQUE INDEX [IX_clients_Name] ON [clients] ([Name]);
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261101105852_AddClientsAndProjects'
)
BEGIN
    CREATE INDEX [IX_project_clients_ClientId] ON [project_clients] ([ClientId]);
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261101105852_AddClientsAndProjects'
)
BEGIN
    CREATE UNIQUE INDEX [IX_project_roles_Name] ON [project_roles] ([Name]);
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261101105852_AddClientsAndProjects'
)
BEGIN
    CREATE UNIQUE INDEX [IX_projects_Code] ON [projects] ([Code]);
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261101105852_AddClientsAndProjects'
)
BEGIN
    CREATE INDEX [IX_projects_CreatedById] ON [projects] ([CreatedById]);
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261101105852_AddClientsAndProjects'
)
BEGIN
    CREATE INDEX [IX_projects_LeadId] ON [projects] ([LeadId]);
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261101105852_AddClientsAndProjects'
)
BEGIN
    CREATE INDEX [IX_projects_PlannedEndDate] ON [projects] ([PlannedEndDate]);
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261101105852_AddClientsAndProjects'
)
BEGIN
    CREATE INDEX [IX_projects_Status_IsArchived] ON [projects] ([Status], [IsArchived]);
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261101105852_AddClientsAndProjects'
)
BEGIN
    INSERT INTO [__EFMigrationsHistory] ([MigrationId], [ProductVersion])
    VALUES (N'20261101105852_AddClientsAndProjects', N'10.0.14');
END;

COMMIT;
GO

BEGIN TRANSACTION;
IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261108205000_AddProjectAssignments'
)
BEGIN
    CREATE TABLE [project_assignments] (
        [Id] int NOT NULL IDENTITY,
        [ProjectId] int NOT NULL,
        [UserId] int NOT NULL,
        [RoleOnProjectId] int NOT NULL,
        [StartDate] date NOT NULL,
        [EndDate] date NULL,
        [RemovalReason] nvarchar(500) NULL,
        [CreatedById] int NOT NULL,
        [CreatedAt] datetime2 NOT NULL,
        CONSTRAINT [PK_project_assignments] PRIMARY KEY ([Id]),
        CONSTRAINT [CK_project_assignments_dates] CHECK ([EndDate] IS NULL OR [EndDate] >= [StartDate]),
        CONSTRAINT [FK_project_assignments_project_roles_RoleOnProjectId] FOREIGN KEY ([RoleOnProjectId]) REFERENCES [project_roles] ([Id]) ON DELETE NO ACTION,
        CONSTRAINT [FK_project_assignments_projects_ProjectId] FOREIGN KEY ([ProjectId]) REFERENCES [projects] ([Id]) ON DELETE NO ACTION,
        CONSTRAINT [FK_project_assignments_users_CreatedById] FOREIGN KEY ([CreatedById]) REFERENCES [users] ([Id]) ON DELETE NO ACTION,
        CONSTRAINT [FK_project_assignments_users_UserId] FOREIGN KEY ([UserId]) REFERENCES [users] ([Id]) ON DELETE NO ACTION
    );
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261108205000_AddProjectAssignments'
)
BEGIN
    CREATE INDEX [IX_project_assignments_CreatedById] ON [project_assignments] ([CreatedById]);
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261108205000_AddProjectAssignments'
)
BEGIN
    EXEC(N'CREATE UNIQUE INDEX [IX_project_assignments_ProjectId_UserId_Active] ON [project_assignments] ([ProjectId], [UserId]) WHERE [EndDate] IS NULL');
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261108205000_AddProjectAssignments'
)
BEGIN
    CREATE INDEX [IX_project_assignments_RoleOnProjectId] ON [project_assignments] ([RoleOnProjectId]);
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261108205000_AddProjectAssignments'
)
BEGIN
    CREATE INDEX [IX_project_assignments_UserId_EndDate] ON [project_assignments] ([UserId], [EndDate]);
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261108205000_AddProjectAssignments'
)
BEGIN
    INSERT INTO [__EFMigrationsHistory] ([MigrationId], [ProductVersion])
    VALUES (N'20261108205000_AddProjectAssignments', N'10.0.14');
END;

COMMIT;
GO

BEGIN TRANSACTION;
IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261115100000_AddReassignments'
)
BEGIN
    ALTER TABLE [project_assignments] ADD [RowVersion] rowversion NOT NULL;
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261115100000_AddReassignments'
)
BEGIN
    CREATE TABLE [reassignments] (
        [Id] int NOT NULL IDENTITY,
        [UserId] int NOT NULL,
        [FromProjectId] int NULL,
        [ToProjectId] int NULL,
        [RoleOnNewProjectId] int NULL,
        [EffectiveDate] date NOT NULL,
        [Reason] nvarchar(1000) NOT NULL,
        [PerformedById] int NOT NULL,
        [TasksHandling] nvarchar(20) NOT NULL,
        [OpenTasksAffectedCount] int NOT NULL DEFAULT 0,
        [AdminOverrideReason] nvarchar(500) NULL,
        [CreatedAt] datetime2 NOT NULL,
        CONSTRAINT [PK_reassignments] PRIMARY KEY ([Id]),
        CONSTRAINT [CK_reassignments_from_or_to] CHECK ([FromProjectId] IS NOT NULL OR [ToProjectId] IS NOT NULL),
        CONSTRAINT [CK_reassignments_from_ne_to] CHECK ([FromProjectId] IS NULL OR [ToProjectId] IS NULL OR [FromProjectId] <> [ToProjectId]),
        CONSTRAINT [FK_reassignments_project_roles_RoleOnNewProjectId] FOREIGN KEY ([RoleOnNewProjectId]) REFERENCES [project_roles] ([Id]) ON DELETE NO ACTION,
        CONSTRAINT [FK_reassignments_projects_FromProjectId] FOREIGN KEY ([FromProjectId]) REFERENCES [projects] ([Id]) ON DELETE NO ACTION,
        CONSTRAINT [FK_reassignments_projects_ToProjectId] FOREIGN KEY ([ToProjectId]) REFERENCES [projects] ([Id]) ON DELETE NO ACTION,
        CONSTRAINT [FK_reassignments_users_PerformedById] FOREIGN KEY ([PerformedById]) REFERENCES [users] ([Id]) ON DELETE NO ACTION,
        CONSTRAINT [FK_reassignments_users_UserId] FOREIGN KEY ([UserId]) REFERENCES [users] ([Id]) ON DELETE NO ACTION
    );
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261115100000_AddReassignments'
)
BEGIN
    CREATE INDEX [IX_reassignments_FromProjectId] ON [reassignments] ([FromProjectId]);
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261115100000_AddReassignments'
)
BEGIN
    CREATE INDEX [IX_reassignments_PerformedById] ON [reassignments] ([PerformedById]);
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261115100000_AddReassignments'
)
BEGIN
    CREATE INDEX [IX_reassignments_RoleOnNewProjectId] ON [reassignments] ([RoleOnNewProjectId]);
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261115100000_AddReassignments'
)
BEGIN
    CREATE INDEX [IX_reassignments_ToProjectId] ON [reassignments] ([ToProjectId]);
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261115100000_AddReassignments'
)
BEGIN
    CREATE INDEX [IX_reassignments_UserId_EffectiveDate] ON [reassignments] ([UserId], [EffectiveDate]);
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261115100000_AddReassignments'
)
BEGIN

                    CREATE TRIGGER TR_Reassignments_PreventModification
                    ON reassignments
                    INSTEAD OF UPDATE, DELETE
                    AS
                    BEGIN
                        SET NOCOUNT ON;
                        THROW 50002, 'Reassignment records are append-only and cannot be modified or deleted. Create a compensating reassignment instead.', 1;
                    END;
                
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261115100000_AddReassignments'
)
BEGIN
    INSERT INTO [__EFMigrationsHistory] ([MigrationId], [ProductVersion])
    VALUES (N'20261115100000_AddReassignments', N'10.0.14');
END;

COMMIT;
GO

BEGIN TRANSACTION;
IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261122100000_AddProgressTracking'
)
BEGIN
    CREATE TABLE [milestones] (
        [Id] int NOT NULL IDENTITY,
        [ProjectId] int NOT NULL,
        [Title] nvarchar(200) NOT NULL,
        [DueDate] date NOT NULL,
        [Completed] bit NOT NULL,
        [CompletedOn] date NULL,
        [DisplayOrder] int NOT NULL,
        [CreatedAt] datetime2 NOT NULL,
        [UpdatedAt] datetime2 NOT NULL,
        CONSTRAINT [PK_milestones] PRIMARY KEY ([Id]),
        CONSTRAINT [FK_milestones_projects_ProjectId] FOREIGN KEY ([ProjectId]) REFERENCES [projects] ([Id]) ON DELETE NO ACTION
    );
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261122100000_AddProgressTracking'
)
BEGIN
    CREATE TABLE [progress_updates] (
        [Id] int NOT NULL IDENTITY,
        [ProjectId] int NOT NULL,
        [Note] nvarchar(1000) NOT NULL,
        [ProgressPercent] int NOT NULL,
        [StatusAtTime] int NOT NULL,
        [ProgressModeAtTime] int NOT NULL,
        [IsAutomated] bit NOT NULL,
        [EffectiveDate] date NOT NULL,
        [CreatedById] int NOT NULL,
        [CreatedAt] datetime2 NOT NULL,
        CONSTRAINT [PK_progress_updates] PRIMARY KEY ([Id]),
        CONSTRAINT [CK_progress_updates_percent] CHECK ([ProgressPercent] >= 0 AND [ProgressPercent] <= 100),
        CONSTRAINT [FK_progress_updates_projects_ProjectId] FOREIGN KEY ([ProjectId]) REFERENCES [projects] ([Id]) ON DELETE NO ACTION,
        CONSTRAINT [FK_progress_updates_users_CreatedById] FOREIGN KEY ([CreatedById]) REFERENCES [users] ([Id]) ON DELETE NO ACTION
    );
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261122100000_AddProgressTracking'
)
BEGIN
    CREATE TABLE [tasks] (
        [Id] int NOT NULL IDENTITY,
        [ProjectId] int NOT NULL,
        [Title] nvarchar(200) NOT NULL,
        [Description] nvarchar(2000) NULL,
        [AssigneeId] int NULL,
        [DueDate] date NOT NULL,
        [Status] nvarchar(20) NOT NULL,
        [IsFlaggedFromReassignment] bit NOT NULL,
        [CreatedAt] datetime2 NOT NULL,
        [UpdatedAt] datetime2 NOT NULL,
        [RowVersion] rowversion NOT NULL,
        CONSTRAINT [PK_tasks] PRIMARY KEY ([Id]),
        CONSTRAINT [FK_tasks_projects_ProjectId] FOREIGN KEY ([ProjectId]) REFERENCES [projects] ([Id]) ON DELETE NO ACTION,
        CONSTRAINT [FK_tasks_users_AssigneeId] FOREIGN KEY ([AssigneeId]) REFERENCES [users] ([Id]) ON DELETE NO ACTION
    );
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261122100000_AddProgressTracking'
)
BEGIN
    CREATE INDEX [IX_milestones_ProjectId] ON [milestones] ([ProjectId]);
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261122100000_AddProgressTracking'
)
BEGIN
    CREATE INDEX [IX_progress_updates_CreatedById] ON [progress_updates] ([CreatedById]);
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261122100000_AddProgressTracking'
)
BEGIN
    CREATE INDEX [IX_progress_updates_ProjectId_CreatedAt] ON [progress_updates] ([ProjectId], [CreatedAt]);
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261122100000_AddProgressTracking'
)
BEGIN
    CREATE INDEX [IX_tasks_AssigneeId_Status] ON [tasks] ([AssigneeId], [Status]);
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261122100000_AddProgressTracking'
)
BEGIN
    CREATE INDEX [IX_tasks_ProjectId] ON [tasks] ([ProjectId]);
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261122100000_AddProgressTracking'
)
BEGIN

                    CREATE TRIGGER TR_ProgressUpdates_PreventModification
                    ON progress_updates
                    INSTEAD OF UPDATE, DELETE
                    AS
                    BEGIN
                        SET NOCOUNT ON;
                        THROW 50003, 'Progress update log entries are append-only and cannot be modified or deleted. Create a new progress update entry instead.', 1;
                    END;
                
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261122100000_AddProgressTracking'
)
BEGIN
    INSERT INTO [__EFMigrationsHistory] ([MigrationId], [ProductVersion])
    VALUES (N'20261122100000_AddProgressTracking', N'10.0.14');
END;

COMMIT;
GO

BEGIN TRANSACTION;
IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261202183903_AddUserAvatars'
)
BEGIN
    CREATE TABLE [user_avatars] (
        [UserId] int NOT NULL,
        [Image] varbinary(max) NOT NULL,
        [ContentType] nvarchar(50) NOT NULL,
        CONSTRAINT [PK_user_avatars] PRIMARY KEY ([UserId]),
        CONSTRAINT [FK_user_avatars_users_UserId] FOREIGN KEY ([UserId]) REFERENCES [users] ([Id]) ON DELETE CASCADE
    );
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261202183903_AddUserAvatars'
)
BEGIN
    INSERT INTO [__EFMigrationsHistory] ([MigrationId], [ProductVersion])
    VALUES (N'20261202183903_AddUserAvatars', N'10.0.14');
END;

COMMIT;
GO


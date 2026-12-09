namespace Tracker.Data.Migrations;

internal static class InitialSchema
{
    public const string Up = """
CREATE TYPE bugtracker.attempt_result AS ENUM (
    'accepted',
    'returned'
);

CREATE TYPE bugtracker.bug_priority AS ENUM (
    'low',
    'medium',
    'high'
);

CREATE TYPE bugtracker.bug_state AS ENUM (
    'waiting',
    'in_work',
    'on_review',
    'closed'
);

CREATE TYPE bugtracker.history_property AS ENUM (
    'state',
    'assignee',
    'priority',
    'deadline',
    'release_url'
);

CREATE DOMAIN bugtracker.nonempty AS text
	CONSTRAINT nonempty_check CHECK ((VALUE ~ '[^[:space:]]'::text));

CREATE TYPE bugtracker.report_state AS ENUM (
    'not_processed',
    'in_processing',
    'processed'
);

CREATE TABLE bugtracker.admin_accounts (
    id uuid DEFAULT uuidv7() NOT NULL,
    login bugtracker.nonempty NOT NULL,
    normalized_login text GENERATED ALWAYS AS (lower(btrim((login)::text))) STORED NOT NULL,
    display_name bugtracker.nonempty NOT NULL,
    password_hash bugtracker.nonempty NOT NULL,
    registered_at timestamp with time zone DEFAULT now() NOT NULL
);

CREATE TABLE bugtracker.attachments (
    id uuid DEFAULT uuidv7() NOT NULL,
    bug_id uuid,
    report_id uuid,
    comment_id uuid,
    file_name bugtracker.nonempty NOT NULL,
    content_type bugtracker.nonempty NOT NULL,
    bytes bytea NOT NULL,
    CONSTRAINT attachments_bytes_check CHECK ((octet_length(bytes) <= 3145728)),
    CONSTRAINT attachments_check CHECK ((num_nonnulls(bug_id, report_id, comment_id) = 1))
);

CREATE TABLE bugtracker.attempts (
    id uuid DEFAULT uuidv7() NOT NULL,
    project_id uuid NOT NULL,
    bug_id uuid NOT NULL,
    submitted_by_id uuid NOT NULL,
    links bugtracker.nonempty[] NOT NULL,
    reviewer_id uuid,
    result bugtracker.attempt_result,
    reason bugtracker.nonempty,
    created_at timestamp with time zone DEFAULT now() NOT NULL,
    reviewed_at timestamp with time zone,
    CONSTRAINT attempts_check CHECK ((((result IS NULL) AND (reviewer_id IS NULL) AND (reviewed_at IS NULL) AND (reason IS NULL)) OR ((result IS NOT NULL) AND (reviewer_id IS NOT NULL) AND (reviewed_at IS NOT NULL) AND (((result = 'accepted'::bugtracker.attempt_result) AND (reason IS NULL)) OR ((result = 'returned'::bugtracker.attempt_result) AND (reason IS NOT NULL)))))),
    CONSTRAINT attempts_check1 CHECK (((reviewed_at IS NULL) OR (reviewed_at >= created_at))),
    CONSTRAINT attempts_links_check CHECK ((((cardinality(links) >= 1) AND (cardinality(links) <= 20)) AND (array_ndims(links) = 1) AND (array_position(links, (NULL::text)::bugtracker.nonempty) IS NULL)))
);

CREATE TABLE bugtracker.bugs (
    id uuid DEFAULT uuidv7() NOT NULL,
    project_id uuid NOT NULL,
    author_id uuid NOT NULL,
    source_report_id uuid,
    assignee_id uuid,
    title bugtracker.nonempty NOT NULL,
    description bugtracker.nonempty NOT NULL,
    reproduction_steps bugtracker.nonempty NOT NULL,
    priority bugtracker.bug_priority NOT NULL,
    state bugtracker.bug_state NOT NULL,
    deadline date,
    release_url bugtracker.nonempty,
    created_at timestamp with time zone DEFAULT now() NOT NULL,
    version integer DEFAULT 1 NOT NULL,
    CONSTRAINT bugs_check CHECK ((((state = 'waiting'::bugtracker.bug_state) AND (assignee_id IS NULL) AND (release_url IS NULL)) OR ((state = ANY (ARRAY['in_work'::bugtracker.bug_state, 'on_review'::bugtracker.bug_state])) AND (assignee_id IS NOT NULL) AND (release_url IS NULL)) OR ((state = 'closed'::bugtracker.bug_state) AND (assignee_id IS NOT NULL) AND (release_url IS NOT NULL)))),
    CONSTRAINT bugs_version_check CHECK ((version > 0))
);

CREATE TABLE bugtracker.comments (
    id uuid DEFAULT uuidv7() NOT NULL,
    project_id uuid NOT NULL,
    bug_id uuid NOT NULL,
    author_id uuid NOT NULL,
    text bugtracker.nonempty NOT NULL,
    is_pinned boolean NOT NULL,
    created_at timestamp with time zone DEFAULT now() NOT NULL
);

CREATE TABLE bugtracker.history (
    id uuid DEFAULT uuidv7() NOT NULL,
    project_id uuid NOT NULL,
    bug_id uuid NOT NULL,
    actor_id uuid NOT NULL,
    operation_id uuid NOT NULL,
    property bugtracker.history_property NOT NULL,
    old_value text,
    new_value text,
    reason text,
    created_at timestamp with time zone DEFAULT now() NOT NULL,
    CONSTRAINT history_check CHECK ((old_value IS DISTINCT FROM new_value)),
    CONSTRAINT history_check1 CHECK (((property <> ALL (ARRAY['priority'::bugtracker.history_property, 'deadline'::bugtracker.history_property])) OR ((reason IS NOT NULL) AND (reason ~ '[^[:space:]]'::text))))
);

CREATE TABLE bugtracker.members (
    id uuid DEFAULT uuidv7() NOT NULL,
    project_id uuid NOT NULL,
    user_id uuid NOT NULL,
    roles integer NOT NULL,
    is_active boolean NOT NULL,
    CONSTRAINT members_check CHECK (((NOT is_active) OR (roles > 0))),
    CONSTRAINT members_roles_check CHECK (((roles >= 0) AND (roles <= 7)))
);

CREATE TABLE bugtracker.notifications (
    id uuid DEFAULT uuidv7() NOT NULL,
    user_id uuid NOT NULL,
    bug_id uuid NOT NULL,
    text bugtracker.nonempty NOT NULL,
    is_read boolean NOT NULL,
    created_at timestamp with time zone DEFAULT now() NOT NULL
);

CREATE TABLE bugtracker.projects (
    id uuid DEFAULT uuidv7() NOT NULL,
    name bugtracker.nonempty NOT NULL,
    description text NOT NULL,
    repository_url text NOT NULL,
    is_archived boolean NOT NULL
);

CREATE TABLE bugtracker.reports (
    id uuid DEFAULT uuidv7() NOT NULL,
    project_id uuid NOT NULL,
    sender_id uuid NOT NULL,
    content bugtracker.nonempty NOT NULL,
    state bugtracker.report_state NOT NULL,
    handler_id uuid,
    explanation bugtracker.nonempty,
    created_at timestamp with time zone DEFAULT now() NOT NULL,
    version integer DEFAULT 1 NOT NULL,
    reproduction_steps bugtracker.nonempty NOT NULL,
    CONSTRAINT reports_check1 CHECK ((((state = 'not_processed'::bugtracker.report_state) AND (handler_id IS NULL) AND (explanation IS NULL)) OR ((state = 'in_processing'::bugtracker.report_state) AND (handler_id IS NOT NULL) AND (explanation IS NULL)) OR ((state = 'processed'::bugtracker.report_state) AND (handler_id IS NOT NULL)))),
    CONSTRAINT reports_version_check CHECK ((version > 0))
);

CREATE TABLE bugtracker.user_photos (
    user_id uuid NOT NULL,
    bytes bytea NOT NULL,
    content_type text NOT NULL,
    CONSTRAINT user_photos_bytes_check CHECK (((octet_length(bytes) >= 1) AND (octet_length(bytes) <= 3145728))),
    CONSTRAINT user_photos_content_type_check CHECK ((content_type = ANY (ARRAY['image/png'::text, 'image/jpeg'::text])))
);

CREATE TABLE bugtracker.users (
    id uuid DEFAULT uuidv7() NOT NULL,
    login bugtracker.nonempty NOT NULL,
    normalized_login text GENERATED ALWAYS AS (lower(btrim((login)::text))) STORED NOT NULL,
    display_name bugtracker.nonempty NOT NULL,
    password_hash bugtracker.nonempty NOT NULL,
    is_active boolean DEFAULT true NOT NULL,
    registered_at timestamp with time zone DEFAULT now() NOT NULL
);

ALTER TABLE ONLY bugtracker.admin_accounts
    ADD CONSTRAINT admin_accounts_pkey PRIMARY KEY (id);

ALTER TABLE ONLY bugtracker.attachments
    ADD CONSTRAINT attachments_pkey PRIMARY KEY (id);

ALTER TABLE ONLY bugtracker.attempts
    ADD CONSTRAINT attempts_pkey PRIMARY KEY (id);

ALTER TABLE ONLY bugtracker.bugs
    ADD CONSTRAINT bugs_pkey PRIMARY KEY (id);

ALTER TABLE ONLY bugtracker.bugs
    ADD CONSTRAINT bugs_project_id_id_key UNIQUE (project_id, id);

ALTER TABLE ONLY bugtracker.comments
    ADD CONSTRAINT comments_pkey PRIMARY KEY (id);

ALTER TABLE ONLY bugtracker.history
    ADD CONSTRAINT history_bug_id_operation_id_property_key UNIQUE (bug_id, operation_id, property);

ALTER TABLE ONLY bugtracker.history
    ADD CONSTRAINT history_pkey PRIMARY KEY (id);

ALTER TABLE ONLY bugtracker.members
    ADD CONSTRAINT members_pkey PRIMARY KEY (id);

ALTER TABLE ONLY bugtracker.members
    ADD CONSTRAINT members_project_id_id_key UNIQUE (project_id, id);

ALTER TABLE ONLY bugtracker.notifications
    ADD CONSTRAINT notifications_pkey PRIMARY KEY (id);

ALTER TABLE ONLY bugtracker.projects
    ADD CONSTRAINT projects_pkey PRIMARY KEY (id);

ALTER TABLE ONLY bugtracker.reports
    ADD CONSTRAINT reports_pkey PRIMARY KEY (id);

ALTER TABLE ONLY bugtracker.reports
    ADD CONSTRAINT reports_project_id_id_key UNIQUE (project_id, id);

ALTER TABLE ONLY bugtracker.user_photos
    ADD CONSTRAINT user_photos_pkey PRIMARY KEY (user_id);

ALTER TABLE ONLY bugtracker.users
    ADD CONSTRAINT users_pkey PRIMARY KEY (id);

CREATE UNIQUE INDEX admin_accounts_normalized_login_key ON bugtracker.admin_accounts USING btree (normalized_login);

CREATE UNIQUE INDEX admin_accounts_singleton_idx ON bugtracker.admin_accounts USING btree ((1));

CREATE INDEX attachments_bug_id_idx ON bugtracker.attachments USING btree (bug_id);

CREATE INDEX attachments_comment_id_idx ON bugtracker.attachments USING btree (comment_id);

CREATE INDEX attachments_report_id_idx ON bugtracker.attachments USING btree (report_id);

CREATE INDEX attempts_bug_id_created_at_idx ON bugtracker.attempts USING btree (bug_id, created_at);

CREATE UNIQUE INDEX attempts_bug_id_idx ON bugtracker.attempts USING btree (bug_id) WHERE (result IS NULL);

CREATE INDEX attempts_project_id_bug_id_idx ON bugtracker.attempts USING btree (project_id, bug_id);

CREATE INDEX attempts_project_id_reviewer_id_idx ON bugtracker.attempts USING btree (project_id, reviewer_id);

CREATE INDEX attempts_project_id_submitted_by_id_idx ON bugtracker.attempts USING btree (project_id, submitted_by_id);

CREATE INDEX bugs_project_id_assignee_id_state_deadline_idx ON bugtracker.bugs USING btree (project_id, assignee_id, state, deadline);

CREATE INDEX bugs_project_id_author_id_idx ON bugtracker.bugs USING btree (project_id, author_id);

CREATE INDEX bugs_project_id_state_created_at_idx ON bugtracker.bugs USING btree (project_id, state, created_at);

CREATE UNIQUE INDEX bugs_source_report_id_key ON bugtracker.bugs USING btree (project_id, source_report_id);

CREATE INDEX comments_bug_id_created_at_idx ON bugtracker.comments USING btree (bug_id, created_at);

CREATE INDEX comments_project_id_author_id_idx ON bugtracker.comments USING btree (project_id, author_id);

CREATE INDEX comments_project_id_bug_id_idx ON bugtracker.comments USING btree (project_id, bug_id);

CREATE INDEX history_bug_id_created_at_id_idx ON bugtracker.history USING btree (bug_id, created_at, id);

CREATE INDEX history_project_id_actor_id_idx ON bugtracker.history USING btree (project_id, actor_id);

CREATE INDEX history_project_id_bug_id_idx ON bugtracker.history USING btree (project_id, bug_id);

CREATE UNIQUE INDEX members_project_id_user_id_key ON bugtracker.members USING btree (project_id, user_id);

CREATE INDEX members_user_id_is_active_idx ON bugtracker.members USING btree (user_id, is_active);

CREATE INDEX notifications_bug_id_idx ON bugtracker.notifications USING btree (bug_id);

CREATE INDEX notifications_user_id_created_at_id_idx ON bugtracker.notifications USING btree (user_id, created_at, id);

CREATE INDEX reports_project_id_handler_id_idx ON bugtracker.reports USING btree (project_id, handler_id);

CREATE INDEX reports_project_id_sender_id_idx ON bugtracker.reports USING btree (project_id, sender_id);

CREATE INDEX reports_project_id_state_created_at_idx ON bugtracker.reports USING btree (project_id, state, created_at);

CREATE UNIQUE INDEX users_normalized_login_key ON bugtracker.users USING btree (normalized_login);

ALTER TABLE ONLY bugtracker.attachments
    ADD CONSTRAINT attachments_bug_id_fkey FOREIGN KEY (bug_id) REFERENCES bugtracker.bugs(id) ON DELETE RESTRICT;

ALTER TABLE ONLY bugtracker.attachments
    ADD CONSTRAINT attachments_comment_id_fkey FOREIGN KEY (comment_id) REFERENCES bugtracker.comments(id) ON DELETE RESTRICT;

ALTER TABLE ONLY bugtracker.attachments
    ADD CONSTRAINT attachments_report_id_fkey FOREIGN KEY (report_id) REFERENCES bugtracker.reports(id) ON DELETE RESTRICT;

ALTER TABLE ONLY bugtracker.attempts
    ADD CONSTRAINT attempts_project_id_bug_id_fkey FOREIGN KEY (project_id, bug_id) REFERENCES bugtracker.bugs(project_id, id) ON DELETE RESTRICT;

ALTER TABLE ONLY bugtracker.attempts
    ADD CONSTRAINT attempts_project_id_reviewer_id_fkey FOREIGN KEY (project_id, reviewer_id) REFERENCES bugtracker.members(project_id, id) ON DELETE RESTRICT;

ALTER TABLE ONLY bugtracker.attempts
    ADD CONSTRAINT attempts_project_id_submitted_by_id_fkey FOREIGN KEY (project_id, submitted_by_id) REFERENCES bugtracker.members(project_id, id) ON DELETE RESTRICT;

ALTER TABLE ONLY bugtracker.bugs
    ADD CONSTRAINT bugs_project_id_assignee_id_fkey FOREIGN KEY (project_id, assignee_id) REFERENCES bugtracker.members(project_id, id) ON DELETE RESTRICT;

ALTER TABLE ONLY bugtracker.bugs
    ADD CONSTRAINT bugs_project_id_author_id_fkey FOREIGN KEY (project_id, author_id) REFERENCES bugtracker.members(project_id, id) ON DELETE RESTRICT;

ALTER TABLE ONLY bugtracker.bugs
    ADD CONSTRAINT bugs_project_id_fkey FOREIGN KEY (project_id) REFERENCES bugtracker.projects(id) ON DELETE RESTRICT;

ALTER TABLE ONLY bugtracker.bugs
    ADD CONSTRAINT bugs_project_id_source_report_id_fkey FOREIGN KEY (project_id, source_report_id) REFERENCES bugtracker.reports(project_id, id) ON DELETE RESTRICT;

ALTER TABLE ONLY bugtracker.comments
    ADD CONSTRAINT comments_project_id_author_id_fkey FOREIGN KEY (project_id, author_id) REFERENCES bugtracker.members(project_id, id) ON DELETE RESTRICT;

ALTER TABLE ONLY bugtracker.comments
    ADD CONSTRAINT comments_project_id_bug_id_fkey FOREIGN KEY (project_id, bug_id) REFERENCES bugtracker.bugs(project_id, id) ON DELETE RESTRICT;

ALTER TABLE ONLY bugtracker.history
    ADD CONSTRAINT history_project_id_actor_id_fkey FOREIGN KEY (project_id, actor_id) REFERENCES bugtracker.members(project_id, id) ON DELETE RESTRICT;

ALTER TABLE ONLY bugtracker.history
    ADD CONSTRAINT history_project_id_bug_id_fkey FOREIGN KEY (project_id, bug_id) REFERENCES bugtracker.bugs(project_id, id) ON DELETE RESTRICT;

ALTER TABLE ONLY bugtracker.members
    ADD CONSTRAINT members_project_id_fkey FOREIGN KEY (project_id) REFERENCES bugtracker.projects(id) ON DELETE RESTRICT;

ALTER TABLE ONLY bugtracker.members
    ADD CONSTRAINT members_user_id_fkey FOREIGN KEY (user_id) REFERENCES bugtracker.users(id) ON DELETE RESTRICT;

ALTER TABLE ONLY bugtracker.notifications
    ADD CONSTRAINT notifications_bug_id_fkey FOREIGN KEY (bug_id) REFERENCES bugtracker.bugs(id) ON DELETE RESTRICT;

ALTER TABLE ONLY bugtracker.notifications
    ADD CONSTRAINT notifications_user_id_fkey FOREIGN KEY (user_id) REFERENCES bugtracker.users(id) ON DELETE RESTRICT;

ALTER TABLE ONLY bugtracker.reports
    ADD CONSTRAINT reports_project_id_fkey FOREIGN KEY (project_id) REFERENCES bugtracker.projects(id) ON DELETE RESTRICT;

ALTER TABLE ONLY bugtracker.reports
    ADD CONSTRAINT reports_project_id_handler_id_fkey FOREIGN KEY (project_id, handler_id) REFERENCES bugtracker.members(project_id, id) ON DELETE RESTRICT;

ALTER TABLE ONLY bugtracker.reports
    ADD CONSTRAINT reports_project_id_sender_id_fkey FOREIGN KEY (project_id, sender_id) REFERENCES bugtracker.members(project_id, id) ON DELETE RESTRICT;

ALTER TABLE ONLY bugtracker.user_photos
    ADD CONSTRAINT user_photos_user_id_fkey FOREIGN KEY (user_id) REFERENCES bugtracker.users(id) ON DELETE CASCADE;

GRANT USAGE ON SCHEMA bugtracker TO bugtracker_service;

GRANT SELECT ON TABLE bugtracker."__EFMigrationsHistory" TO bugtracker_service;

GRANT SELECT ON TABLE bugtracker.admin_accounts TO bugtracker_service;

GRANT SELECT ON TABLE bugtracker.attachments TO bugtracker_service;

GRANT INSERT(bug_id) ON TABLE bugtracker.attachments TO bugtracker_service;

GRANT INSERT(report_id) ON TABLE bugtracker.attachments TO bugtracker_service;

GRANT INSERT(comment_id) ON TABLE bugtracker.attachments TO bugtracker_service;

GRANT INSERT(file_name) ON TABLE bugtracker.attachments TO bugtracker_service;

GRANT INSERT(content_type) ON TABLE bugtracker.attachments TO bugtracker_service;

GRANT INSERT(bytes) ON TABLE bugtracker.attachments TO bugtracker_service;

GRANT SELECT ON TABLE bugtracker.attempts TO bugtracker_service;

GRANT INSERT(project_id) ON TABLE bugtracker.attempts TO bugtracker_service;

GRANT INSERT(bug_id) ON TABLE bugtracker.attempts TO bugtracker_service;

GRANT INSERT(submitted_by_id) ON TABLE bugtracker.attempts TO bugtracker_service;

GRANT INSERT(links) ON TABLE bugtracker.attempts TO bugtracker_service;

GRANT INSERT(reviewer_id),UPDATE(reviewer_id) ON TABLE bugtracker.attempts TO bugtracker_service;

GRANT INSERT(result),UPDATE(result) ON TABLE bugtracker.attempts TO bugtracker_service;

GRANT INSERT(reason),UPDATE(reason) ON TABLE bugtracker.attempts TO bugtracker_service;

GRANT INSERT(created_at) ON TABLE bugtracker.attempts TO bugtracker_service;

GRANT INSERT(reviewed_at),UPDATE(reviewed_at) ON TABLE bugtracker.attempts TO bugtracker_service;

GRANT SELECT ON TABLE bugtracker.bugs TO bugtracker_service;

GRANT INSERT(project_id) ON TABLE bugtracker.bugs TO bugtracker_service;

GRANT INSERT(author_id) ON TABLE bugtracker.bugs TO bugtracker_service;

GRANT INSERT(source_report_id) ON TABLE bugtracker.bugs TO bugtracker_service;

GRANT INSERT(assignee_id),UPDATE(assignee_id) ON TABLE bugtracker.bugs TO bugtracker_service;

GRANT INSERT(title) ON TABLE bugtracker.bugs TO bugtracker_service;

GRANT INSERT(description) ON TABLE bugtracker.bugs TO bugtracker_service;

GRANT INSERT(reproduction_steps) ON TABLE bugtracker.bugs TO bugtracker_service;

GRANT INSERT(priority),UPDATE(priority) ON TABLE bugtracker.bugs TO bugtracker_service;

GRANT INSERT(state),UPDATE(state) ON TABLE bugtracker.bugs TO bugtracker_service;

GRANT INSERT(deadline),UPDATE(deadline) ON TABLE bugtracker.bugs TO bugtracker_service;

GRANT INSERT(release_url),UPDATE(release_url) ON TABLE bugtracker.bugs TO bugtracker_service;

GRANT INSERT(created_at) ON TABLE bugtracker.bugs TO bugtracker_service;

GRANT INSERT(version),UPDATE(version) ON TABLE bugtracker.bugs TO bugtracker_service;

GRANT SELECT ON TABLE bugtracker.comments TO bugtracker_service;

GRANT INSERT(project_id) ON TABLE bugtracker.comments TO bugtracker_service;

GRANT INSERT(bug_id) ON TABLE bugtracker.comments TO bugtracker_service;

GRANT INSERT(author_id) ON TABLE bugtracker.comments TO bugtracker_service;

GRANT INSERT(text) ON TABLE bugtracker.comments TO bugtracker_service;

GRANT INSERT(is_pinned),UPDATE(is_pinned) ON TABLE bugtracker.comments TO bugtracker_service;

GRANT INSERT(created_at) ON TABLE bugtracker.comments TO bugtracker_service;

GRANT SELECT ON TABLE bugtracker.history TO bugtracker_service;

GRANT INSERT(project_id) ON TABLE bugtracker.history TO bugtracker_service;

GRANT INSERT(bug_id) ON TABLE bugtracker.history TO bugtracker_service;

GRANT INSERT(actor_id) ON TABLE bugtracker.history TO bugtracker_service;

GRANT INSERT(operation_id) ON TABLE bugtracker.history TO bugtracker_service;

GRANT INSERT(property) ON TABLE bugtracker.history TO bugtracker_service;

GRANT INSERT(old_value) ON TABLE bugtracker.history TO bugtracker_service;

GRANT INSERT(new_value) ON TABLE bugtracker.history TO bugtracker_service;

GRANT INSERT(reason) ON TABLE bugtracker.history TO bugtracker_service;

GRANT INSERT(created_at) ON TABLE bugtracker.history TO bugtracker_service;

GRANT SELECT ON TABLE bugtracker.members TO bugtracker_service;

GRANT INSERT(project_id) ON TABLE bugtracker.members TO bugtracker_service;

GRANT INSERT(user_id) ON TABLE bugtracker.members TO bugtracker_service;

GRANT INSERT(roles),UPDATE(roles) ON TABLE bugtracker.members TO bugtracker_service;

GRANT INSERT(is_active),UPDATE(is_active) ON TABLE bugtracker.members TO bugtracker_service;

GRANT SELECT ON TABLE bugtracker.notifications TO bugtracker_service;

GRANT INSERT(user_id) ON TABLE bugtracker.notifications TO bugtracker_service;

GRANT INSERT(bug_id) ON TABLE bugtracker.notifications TO bugtracker_service;

GRANT INSERT(text) ON TABLE bugtracker.notifications TO bugtracker_service;

GRANT INSERT(is_read),UPDATE(is_read) ON TABLE bugtracker.notifications TO bugtracker_service;

GRANT INSERT(created_at) ON TABLE bugtracker.notifications TO bugtracker_service;

GRANT SELECT ON TABLE bugtracker.projects TO bugtracker_service;

GRANT INSERT(name),UPDATE(name) ON TABLE bugtracker.projects TO bugtracker_service;

GRANT INSERT(description),UPDATE(description) ON TABLE bugtracker.projects TO bugtracker_service;

GRANT INSERT(repository_url),UPDATE(repository_url) ON TABLE bugtracker.projects TO bugtracker_service;

GRANT INSERT(is_archived),UPDATE(is_archived) ON TABLE bugtracker.projects TO bugtracker_service;

GRANT SELECT ON TABLE bugtracker.reports TO bugtracker_service;

GRANT INSERT(project_id) ON TABLE bugtracker.reports TO bugtracker_service;

GRANT INSERT(sender_id) ON TABLE bugtracker.reports TO bugtracker_service;

GRANT INSERT(content) ON TABLE bugtracker.reports TO bugtracker_service;

GRANT INSERT(state),UPDATE(state) ON TABLE bugtracker.reports TO bugtracker_service;

GRANT INSERT(handler_id),UPDATE(handler_id) ON TABLE bugtracker.reports TO bugtracker_service;

GRANT INSERT(explanation),UPDATE(explanation) ON TABLE bugtracker.reports TO bugtracker_service;

GRANT INSERT(created_at) ON TABLE bugtracker.reports TO bugtracker_service;

GRANT INSERT(version),UPDATE(version) ON TABLE bugtracker.reports TO bugtracker_service;

GRANT INSERT(reproduction_steps) ON TABLE bugtracker.reports TO bugtracker_service;

GRANT SELECT,INSERT,DELETE,UPDATE ON TABLE bugtracker.user_photos TO bugtracker_service;

GRANT SELECT ON TABLE bugtracker.users TO bugtracker_service;

GRANT INSERT(login) ON TABLE bugtracker.users TO bugtracker_service;

GRANT INSERT(display_name) ON TABLE bugtracker.users TO bugtracker_service;

GRANT INSERT(password_hash),UPDATE(password_hash) ON TABLE bugtracker.users TO bugtracker_service;

GRANT UPDATE(is_active) ON TABLE bugtracker.users TO bugtracker_service;

ALTER DEFAULT PRIVILEGES FOR ROLE bugtracker_owner IN SCHEMA bugtracker GRANT SELECT ON TABLES TO bugtracker_service;
""";

    public const string Down = """
ALTER DEFAULT PRIVILEGES FOR ROLE bugtracker_owner IN SCHEMA bugtracker REVOKE SELECT ON TABLES FROM bugtracker_service;
DROP TABLE bugtracker.notifications, bugtracker.history, bugtracker.attachments, bugtracker.comments,
    bugtracker.attempts, bugtracker.bugs, bugtracker.reports, bugtracker.members, bugtracker.projects,
    bugtracker.user_photos, bugtracker.users, bugtracker.admin_accounts;
DROP TYPE bugtracker.attempt_result, bugtracker.bug_priority, bugtracker.bug_state,
    bugtracker.history_property, bugtracker.report_state;
DROP DOMAIN bugtracker.nonempty;
REVOKE SELECT ON TABLE bugtracker."__EFMigrationsHistory" FROM bugtracker_service;
REVOKE USAGE ON SCHEMA bugtracker FROM bugtracker_service;
""";
}
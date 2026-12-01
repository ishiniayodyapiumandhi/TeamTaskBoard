USE teamflow_dev;

ALTER TABLE task_activity ADD COLUMN reminder_key VARCHAR(90) NULL,
    ADD UNIQUE KEY ux_activity_reminder (reminder_key);

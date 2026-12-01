USE teamflow_dev;

CREATE TABLE task_activity (
    id INT AUTO_INCREMENT PRIMARY KEY,
    task_id INT NOT NULL,
    actor_id INT NOT NULL,
    action VARCHAR(40) NOT NULL,
    created_at DATETIME(6) NOT NULL,
    INDEX ix_activity_task (task_id, id),
    FOREIGN KEY (task_id) REFERENCES tasks(id) ON DELETE CASCADE,
    FOREIGN KEY (actor_id) REFERENCES users(id) ON DELETE RESTRICT
) ENGINE=InnoDB;

CREATE TABLE task_notifications (
    id INT AUTO_INCREMENT PRIMARY KEY,
    activity_id INT NOT NULL,
    recipient_id INT NOT NULL,
    read_at DATETIME(6) NULL,
    UNIQUE KEY ux_notification_delivery (activity_id, recipient_id),
    INDEX ix_notification_inbox (recipient_id, id),
    FOREIGN KEY (activity_id) REFERENCES task_activity(id) ON DELETE CASCADE,
    FOREIGN KEY (recipient_id) REFERENCES users(id) ON DELETE CASCADE
) ENGINE=InnoDB;

USE teamflow_dev;

CREATE TABLE conversations (
    id INT AUTO_INCREMENT PRIMARY KEY,
    workspace_id INT NOT NULL,
    project_id INT NULL,
    first_user_id INT NULL,
    second_user_id INT NULL,
    scope_key VARCHAR(150) NOT NULL,
    name VARCHAR(100) NOT NULL,
    UNIQUE KEY ux_conversation_scope (workspace_id, scope_key),
    FOREIGN KEY (workspace_id) REFERENCES workspaces(id),
    FOREIGN KEY (project_id) REFERENCES projects(id) ON DELETE CASCADE,
    FOREIGN KEY (first_user_id) REFERENCES users(id),
    FOREIGN KEY (second_user_id) REFERENCES users(id),
    CHECK ((first_user_id IS NULL AND second_user_id IS NULL) OR
        (first_user_id IS NOT NULL AND second_user_id IS NOT NULL AND first_user_id < second_user_id AND project_id IS NULL))
) ENGINE=InnoDB;

CREATE TABLE messages (
    id INT AUTO_INCREMENT PRIMARY KEY,
    conversation_id INT NOT NULL,
    author_id INT NOT NULL,
    content VARCHAR(2000) NOT NULL,
    created_at DATETIME(6) NOT NULL,
    updated_at DATETIME(6) NULL,
    INDEX ix_message_history (conversation_id, id),
    INDEX ix_message_rate (author_id, created_at),
    FOREIGN KEY (conversation_id) REFERENCES conversations(id) ON DELETE CASCADE,
    FOREIGN KEY (author_id) REFERENCES users(id)
) ENGINE=InnoDB;

CREATE TABLE conversation_reads (
    conversation_id INT NOT NULL,
    user_id INT NOT NULL,
    last_read_id INT NOT NULL,
    PRIMARY KEY (conversation_id, user_id),
    FOREIGN KEY (conversation_id) REFERENCES conversations(id) ON DELETE CASCADE,
    FOREIGN KEY (user_id) REFERENCES users(id)
) ENGINE=InnoDB;

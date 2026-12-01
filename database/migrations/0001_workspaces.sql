USE teamflow_dev;

CREATE TABLE workspaces (
    id INT AUTO_INCREMENT PRIMARY KEY,
    name VARCHAR(150) NOT NULL,
    description TEXT NULL,
    created_by_user_id INT NOT NULL,
    created_at DATETIME(6) NOT NULL,
    updated_at DATETIME(6) NOT NULL,
    archived_at DATETIME(6) NULL,
    CONSTRAINT fk_workspace_creator FOREIGN KEY (created_by_user_id) REFERENCES users(id)
) ENGINE=InnoDB;

CREATE TABLE workspace_members (
    workspace_id INT NOT NULL,
    user_id INT NOT NULL,
    role ENUM('Owner', 'Admin', 'Member', 'Viewer') NOT NULL,
    status ENUM('Active', 'Revoked') NOT NULL,
    joined_at DATETIME(6) NOT NULL,
    revoked_at DATETIME(6) NULL,
    PRIMARY KEY (workspace_id, user_id),
    INDEX idx_workspace_member_user (user_id, status, workspace_id),
    CONSTRAINT fk_membership_workspace FOREIGN KEY (workspace_id) REFERENCES workspaces(id),
    CONSTRAINT fk_membership_user FOREIGN KEY (user_id) REFERENCES users(id)
) ENGINE=InnoDB;

ALTER TABLE projects
    ADD COLUMN workspace_id INT NULL,
    ADD INDEX idx_project_workspace_owner (workspace_id, owner_id, id),
    ADD CONSTRAINT fk_project_workspace FOREIGN KEY (workspace_id) REFERENCES workspaces(id);

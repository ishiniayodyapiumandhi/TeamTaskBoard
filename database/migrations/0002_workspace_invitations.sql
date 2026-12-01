USE teamflow_dev;

CREATE TABLE workspace_invitations (
    id INT AUTO_INCREMENT PRIMARY KEY,
    workspace_id INT NOT NULL,
    email VARCHAR(255) NOT NULL,
    role VARCHAR(16) NOT NULL,
    token_hash CHAR(64) CHARACTER SET ascii COLLATE ascii_bin NOT NULL,
    expires_at DATETIME(6) NOT NULL,
    accepted_at DATETIME(6) NULL,
    cancelled_at DATETIME(6) NULL,
    UNIQUE KEY uq_workspace_invitation_token (token_hash),
    INDEX idx_workspace_invitation_workspace (workspace_id, id),
    CONSTRAINT fk_invitation_workspace FOREIGN KEY (workspace_id) REFERENCES workspaces(id),
    CONSTRAINT ck_invitation_role CHECK (role IN ('Admin', 'Member', 'Viewer'))
) ENGINE=InnoDB;

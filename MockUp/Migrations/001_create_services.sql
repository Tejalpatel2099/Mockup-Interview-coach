-- Migration 001: Create services table
-- Run against the `mockup` database before starting the application.
-- Seeds initial data from wwwroot/data/services.json.

CREATE TABLE IF NOT EXISTS services (
    service_id      INT              NOT NULL AUTO_INCREMENT,
    name            VARCHAR(100)     NOT NULL,
    description     TEXT             NOT NULL,
    category        VARCHAR(50)      NOT NULL,
    value           DECIMAL(10, 2)   NOT NULL DEFAULT 0.00,
    is_premium_only TINYINT(1)       NOT NULL DEFAULT 0,
    is_available    TINYINT(1)       NOT NULL DEFAULT 1,
    PRIMARY KEY (service_id)
);

INSERT INTO services (service_id, name, description, category, value, is_premium_only, is_available)
VALUES
    (1, 'Job Summary and Key Themes',
     'AI extracts key skills, themes, and focus areas from the job description',
     'Analysis', 4.99, 0, 1),
    (2, 'Company Brief',
     'AI-generated brief on what the company does and interview context to verify',
     'Research', 4.99, 0, 1),
    (3, 'Elevator Pitch',
     'A tailored tell-me-about-yourself answer based on the role and resume',
     'Positioning', 4.99, 0, 1),
    (4, 'Fit Analysis',
     'Strengths and gaps between the candidate profile and role requirements',
     'Analysis', 4.99, 0, 1),
    (5, 'Practice Questions',
     'Tailored behavioral, technical, and case-style questions for the role',
     'Practice', 7.99, 0, 1),
    (6, 'Questions to Ask the Interviewer',
     'Role-specific questions the candidate can ask at the end of the interview',
     'Planning', 4.99, 0, 1),
    (7, 'Resume Talking Points',
     'Resume-based talking points that align with the job description',
     'Positioning', 4.99, 0, 1)
ON DUPLICATE KEY UPDATE
    name            = VALUES(name),
    description     = VALUES(description),
    category        = VALUES(category),
    value           = VALUES(value),
    is_premium_only = VALUES(is_premium_only);
-- Note: is_available is intentionally excluded from the ON DUPLICATE KEY UPDATE
-- so that re-running this seed does not restore deactivated services.

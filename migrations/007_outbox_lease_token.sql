ALTER TABLE outbox_messages ADD COLUMN IF NOT EXISTS lease_token UUID NULL;

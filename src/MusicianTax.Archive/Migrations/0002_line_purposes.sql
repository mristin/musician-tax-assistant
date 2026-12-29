-- D43. Set when the user corrects a document's line items: a JSON array with one purpose
-- (or null for the document's own) per line of fields_json.line_items. NULL when the lines
-- were never corrected; the tax draft then does not split the document by its lines.
ALTER TABLE documents ADD COLUMN line_purposes_json TEXT;

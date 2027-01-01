-- D48. The share of business use in percent (0-100) of an expense that is used privately
-- too (a laptop, a phone), entered by the user in review. NULL when it was never entered:
-- the whole document counts, and a document with the purpose "mixed" stays out of the
-- tax draft until it is split by hand.
ALTER TABLE documents ADD COLUMN business_share INTEGER;

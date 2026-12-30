export type CollectionCardManifest = { forEntityTypes?: readonly string[] };

/** True when this Umbraco version registers a collection card for media (later 17.x and 18). */
export function hasMediaCollectionCard(cards: readonly CollectionCardManifest[]): boolean {
  return cards.some((card) => card.forEntityTypes?.includes("media"));
}

import type { MatchConfidence, RecommendationReason } from './model'

const lower = (value: string) => value.toLocaleLowerCase('tr')

const capitalise = (value: string) => value.charAt(0).toLocaleUpperCase('tr') + value.slice(1)

function joinGenres(genres: readonly string[]) {
  const names = genres.map(lower)
  return names.length > 1 ? `${names.slice(0, -1).join(', ')} ve ${names.at(-1)}` : (names[0] ?? '')
}

/** Turkish sentence for the API's structured reason. */
export function reasonText(reason: RecommendationReason, confidence: MatchConfidence): string {
  const sentence = (() => {
    switch (reason.kind) {
      case 'TasteMatch': {
        if (reason.genres.length === 0) return 'Beğendiğin yapımlara benziyor.'
        // "yapım" covers films and series alike; the sentence opens with a genre name, so it is capitalised here.
        const liked = capitalise(`${joinGenres(reason.genres)} yapımlarını seviyorsun`)
        return reason.similarTitle ? `${liked} ve ${reason.similarTitle} gibi yapımları beğendin.` : `${liked}.`
      }
      case 'BecauseYouLiked': {
        // No case endings on titles: they would need the reader's pronunciation (“Inception’ı”).
        const titles = reason.likedTitles ?? []
        if (titles.length === 0) return 'Beğendiğin yapımlara benziyor.'
        return titles.length > 1 ? `Bunları beğendiğin için: ${titles.join(' ve ')}.` : `Bunu beğendiğin için: ${titles[0]}.`
      }
      case 'Exploration':
        return reason.genres[0]
          ? `Keşif önerisi: ${lower(reason.genres[0])} tarafında yeni bir şey dene.`
          : 'Keşif önerisi: zevkinin biraz dışına çık.'
      case 'HighlyRated':
        return 'Yüksek puanlı ve çok sevilen bir yapım.'
      case 'Popular':
        return 'Bu aralar çok konuşuluyor.'
    }
  })()

  return confidence === 'None' || confidence === 'Low' ? `${sentence} Seni tanıdıkça bu oran netleşecek.` : sentence
}

export function progressCopy(confidence: MatchConfidence) {
  switch (confidence) {
    case 'High':
      return { title: 'Seni iyi tanıyoruz', body: 'Öneriler artık zevkine göre şekilleniyor.' }
    case 'Medium':
      return { title: 'Zevkin netleşiyor', body: 'Her kararın önerilerini biraz daha keskinleştiriyor.' }
    default:
      return { title: 'Zevkini tanıyoruz…', body: 'Daha iyi öneriler için birkaç film daha değerlendir.' }
  }
}

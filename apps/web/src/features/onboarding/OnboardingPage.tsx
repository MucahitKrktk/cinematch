import { useMutation, useQuery, useQueryClient } from '@tanstack/react-query'
import { ArrowLeft } from 'lucide-react'
import { useEffect, useMemo, useState } from 'react'
import { fetchMe, type User } from '@/features/auth/api/authApi'
import { updateUser } from '@/features/auth/model/sessionStore'
import { homeQueryKeys } from '@/features/home/api/homeFeed'
import { ApiError } from '@/shared/api/httpClient'
import { usePrefersReducedMotion } from '@/shared/motion/usePrefersReducedMotion'
import { Button } from '@/shared/ui/Button'
import { ErrorState } from '@/shared/ui/ErrorState'
import { FormAlert } from '@/shared/ui/FormAlert'
import { Skeleton } from '@/shared/ui/Skeleton'
import { completeOnboarding, fetchOnboardingCatalog, onboardingQueryKeys } from './api/onboardingApi'
import { choosePreference, emptySelection, toggleWatched, toRequest, type Selection } from './model/selection'
import { ActionBar } from './ui/ActionBar'
import { OnboardingFinish } from './ui/OnboardingFinish'
import { OnboardingHeader } from './ui/OnboardingHeader'
import { PosterToggle } from './ui/PosterToggle'
import { PreferenceRow } from './ui/PreferenceRow'
import { StepIntro } from './ui/StepIntro'

type Step = 'watched' | 'preference'

const posterGrid = 'grid grid-cols-3 gap-x-3 gap-y-5 sm:grid-cols-4 md:grid-cols-5 lg:grid-cols-7 2xl:grid-cols-8'
const FINISH_MS = 2000

export function OnboardingPage() {
  const queryClient = useQueryClient()
  const reducedMotion = usePrefersReducedMotion()
  const [step, setStep] = useState<Step>('watched')
  const [selection, setSelection] = useState<Selection>(emptySelection)
  const [completedUser, setCompletedUser] = useState<User>()

  const catalog = useQuery({
    queryKey: onboardingQueryKeys.catalog,
    queryFn: ({ signal }) => fetchOnboardingCatalog(signal),
  })
  const mediaById = useMemo(() => new Map(catalog.data?.map((m) => [m.id, m])), [catalog.data])

  const submit = useMutation({
    mutationFn: completeOnboarding,
    onSuccess: setCompletedUser,
    onError: async (error) => {
      // Another tab/request already completed onboarding: adopt the server state.
      if (error instanceof ApiError && error.status === 409) setCompletedUser(await fetchMe())
    },
  })

  // Hold the closing message briefly, then hand over to the app (route guards redirect once the session updates).
  useEffect(() => {
    if (!completedUser) return
    const id = window.setTimeout(() => {
      void queryClient.invalidateQueries({ queryKey: homeQueryKeys.all })
      updateUser(completedUser)
    }, reducedMotion ? 600 : FINISH_MS)
    return () => window.clearTimeout(id)
  }, [completedUser, queryClient, reducedMotion])

  if (completedUser) return <OnboardingFinish />

  const skip = () => submit.mutate([])
  const finish = () => submit.mutate(toRequest(selection))
  const selectedCount = selection.size

  return (
    <div className="min-h-dvh pb-32">
      <OnboardingHeader step={step === 'watched' ? 1 : 2} onSkip={skip} skipping={submit.isPending} />

      <main key={step} className="mx-auto max-w-[92rem] animate-page-in px-(--gutter) pt-10 sm:pt-14">
        {step === 'watched' ? (
          <>
            <StepIntro
              eyebrow="Zevkini tanıyalım · 1 / 2"
              title={
                <>
                  Daha önce <em className="text-emphasis">izlediklerini seç.</em>
                </>
              }
              description="10 film kaydır, seni tanısın; sonra ne izleyeceğini sen aramazsın. İlk adım bu: izlediklerinden birkaçına dokun."
            />
            <section aria-label="Film seçimi" className="mt-10">
              {catalog.isPending ? (
                <div className={posterGrid} aria-busy="true">
                  {Array.from({ length: 14 }, (_, i) => (
                    <Skeleton key={i} className="aspect-[2/3]" />
                  ))}
                </div>
              ) : catalog.isError ? (
                <ErrorState title="Filmler yüklenemedi." onRetry={() => void catalog.refetch()} />
              ) : (
                <div className={posterGrid}>
                  {catalog.data.map((media) => (
                    <PosterToggle
                      key={media.id}
                      media={media}
                      selected={selection.has(media.id)}
                      onToggle={() => setSelection((s) => toggleWatched(s, media.id))}
                    />
                  ))}
                </div>
              )}
            </section>
          </>
        ) : (
          <>
            <StepIntro
              eyebrow="Zevkini tanıyalım · 2 / 2"
              title={
                <>
                  Peki, <em className="text-emphasis">nasıl buldun?</em>
                </>
              }
              description="İstediklerini işaretle, gerisini boş bırakabilirsin. İzlemiş olman da bize çok şey anlatıyor."
            />
            <ul className="mt-10 grid gap-3 xl:grid-cols-2">
              {[...selection].map(([mediaId, preference]) => {
                const media = mediaById.get(mediaId)
                return (
                  media && (
                    <PreferenceRow
                      key={mediaId}
                      media={media}
                      preference={preference}
                      onChoose={(choice) => setSelection((s) => choosePreference(s, mediaId, choice))}
                    />
                  )
                )
              })}
            </ul>
          </>
        )}

        {submit.isError && !(submit.error instanceof ApiError && submit.error.status === 409) && (
          <div className="mt-8 max-w-xl">
            <FormAlert>Seçimlerin kaydedilemedi. Tekrar dener misin?</FormAlert>
          </div>
        )}
      </main>

      {step === 'watched' ? (
        <ActionBar status={selectedCount === 0 ? 'Henüz film seçmedin' : `${selectedCount} film seçildi`}>
          <Button variant="primary" onClick={() => setStep('preference')} disabled={selectedCount === 0}>
            Devam et
          </Button>
        </ActionBar>
      ) : (
        <ActionBar status={`${selectedCount} film`}>
          <Button variant="ghost" onClick={() => setStep('watched')} disabled={submit.isPending}>
            <ArrowLeft aria-hidden /> Geri
          </Button>
          <Button variant="primary" onClick={finish} disabled={submit.isPending}>
            {submit.isPending ? 'Kaydediliyor…' : 'Bitir'}
          </Button>
        </ActionBar>
      )}
    </div>
  )
}

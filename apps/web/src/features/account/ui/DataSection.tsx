import { useMutation } from '@tanstack/react-query'
import { Download } from 'lucide-react'
import { Button } from '@/shared/ui/Button'
import { FormAlert } from '@/shared/ui/FormAlert'
import { exportAccountData } from '../api/accountApi'
import { toAccountError } from '../model/accountErrors'
import { downloadJson, exportFileName } from '../model/exportFile'
import { SettingsSection } from './SettingsSection'

export function DataSection() {
  const mutation = useMutation({
    mutationFn: exportAccountData,
    onSuccess: (data) => downloadJson(data, exportFileName(new Date())),
  })

  return (
    <SettingsSection
      title="Verilerin"
      description="Hesabınla ilgili tuttuğumuz her şeyi — kütüphanen, puanların, listelerin, geçmişin ve önerilerde gördüklerin — tek bir JSON dosyası olarak indir. Dosyada yalnızca senin verilerin bulunur."
    >
      <div className="flex flex-col items-start gap-4">
        {mutation.isError && <FormAlert>{toAccountError(mutation.error).message}</FormAlert>}
        <Button variant="secondary" className="border-line-strong bg-surface text-fg" disabled={mutation.isPending} onClick={() => mutation.mutate()}>
          <Download aria-hidden /> {mutation.isPending ? 'Hazırlanıyor…' : 'Verilerimi indir'}
        </Button>
      </div>
    </SettingsSection>
  )
}

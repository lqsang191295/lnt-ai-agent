import { Accordion, AccordionContent, AccordionItem, AccordionTrigger } from "@/components/ui/accordion";
import { type KnowledgeSource } from "@/types/knowledge";

export function PolicySources({ sources = [] }: { sources?: KnowledgeSource[] }) {
  if (!sources.length) return null;
  return (
    <Accordion type="multiple" aria-label="Nguồn quy trình">
      {sources.map((source, index) => (
        <AccordionItem key={index} value={String(index)}>
          <AccordionTrigger className="text-left">
            <span className="min-w-0 wrap-break-word">
              {source.fileName} · {source.location}
            </span>
          </AccordionTrigger>
          <AccordionContent>
            <p className="mb-2 text-muted-foreground">{source.excerpt}</p>
            <a className="font-medium text-primary underline" href={source.url}>
              Tải tài liệu gốc
            </a>
          </AccordionContent>
        </AccordionItem>
      ))}
    </Accordion>
  );
}

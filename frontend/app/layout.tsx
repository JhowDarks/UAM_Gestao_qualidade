import type { Metadata } from "next";
import { SessaoProvider } from "@/components/Sessao";
import "./globals.css";

export const metadata: Metadata = { title: "Reservas de Salas" };

export default function RootLayout({ children }: { children: React.ReactNode }) {
  return (
    <html lang="pt-BR">
      <body>
        <SessaoProvider>{children}</SessaoProvider>
      </body>
    </html>
  );
}

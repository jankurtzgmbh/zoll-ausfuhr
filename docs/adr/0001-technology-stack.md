# 0001 Technology stack

## Context
The application runs on Windows office PCs, must read and modify PDFs, write XML for customs software and be maintainable as open source.

## Decision
C# on .NET 10 (LTS), WinForms desktop UI, PdfPig for text extraction, PDFsharp 6 for writing, PDFtoImage (PDFium) for page rendering, Serilog, xUnit v3, Velopack for installation and updates. Only permissive licences.

## Consequences
Windows-only. Content-stream editing with PDFsharp is the main technical risk and is prototyped first. WPF/Avalonia remain options for a later UI rewrite because no logic lives in the UI.

## Status
Accepted

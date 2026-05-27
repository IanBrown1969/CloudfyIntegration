# Cloudfy AI Integration Specification (.NET 8)

## 1. Document Control & Version History

| Version | Date | Author | Description | Status |
| :--- | :--- | :--- | :--- | :--- |
| **v1.0.0** | 2026-05-26 | Antigravity AI | Initial Specification Draft | Superceded |
| **v1.1.0** | 2026-05-26 | Antigravity AI | Updated to .NET 8 C# & Pluggable ERP Architecture | Superceded |
| **v1.2.0** | 2026-05-26 | Antigravity AI | Added Dynamic Field Mapping Screen & Query Builder Specs | Superceded |
| **v1.3.0** | 2026-05-26 | Antigravity AI | Added Three Supported ERP Connection Methodologies | Superceded |
| **v1.4.0** | 2026-05-26 | Antigravity AI | Added AI Swagger & OpenAPI Ingestion & Discovery Engine | Superceded |
| **v1.5.0** | 2026-05-26 | Antigravity AI | Expanded to Unified AI API & Technical Document Explorer | Superceded |
| **v1.6.0** | 2026-05-27 | Antigravity AI | Incorporated Azure Hybrid Hub-and-Spoke Client Topology | Superceded |
| **v1.7.0** | 2026-05-27 | Antigravity AI | Added SOLID Principles Mandate & Architectural Testing | **Under Review** |

---

## 2. Executive Summary

In B2B e-commerce, complexity is the default. Multi-tiered customer pricing, massive catalogs, complex purchase orders (POs) submitted as unstructured files, and deep ERP integrations are standard. **Cloudfy AI Integration** is a comprehensive, state-of-the-art suite designed to seamlessly bridge the **Cloudfy B2B Ecommerce Platform** with advanced Large Language Models (LLMs) and Vector Databases. 

By utilizing **.NET 8 (C#)**, this integration provides a highly performant, type-safe, and modular gateway. Crucially, the entire codebase strictly adheres to **SOLID Principles** (Single Responsibility, Open/Closed, Liskov Substitution, Interface Segregation, and Dependency Inversion). These architectural boundaries are enforced programmatically via **Architectural Unit Tests** to prevent code regression as new ERP connectors are built.

Specifically, the application incorporates:
1. An **Azure Integration Hub (Central Platform)**: Hosted in Azure, it processes AI-powered multi-modal PO parsing, semantic catalog recommendations, RAG services, and pushes validated payloads to Cloudfy e-commerce APIs.
2. An **On-Premise Windows Client Agent (Spoke Client)**: Installed locally on each customer's internal server, it bridges on-premise ERP platforms directly behind corporate firewalls.
3. A **Pluggable ERP Architecture** running within the Spoke Client, supporting dynamic connector hot-swapping.
4. Support for **Three Local ERP Connection Methodologies**:
   *   **Direct SQL**: Read-only ADO.NET/Dapper queries directly to Microsoft SQL Server on the hosts platform.
   *   **ERP SDK**: Safe COM-isolated execution wrappers for proprietary native client SDKs.
   *   **API Endpoints**: Rate-limited, Polly-backed Http Clients calling local/external REST/SOAP endpoints.
5. A **Dynamic Field Mapping & Query Transformation Engine** with a visual mapping screen hosted on the spoke agent to map schemas and evaluate queries before pushing standard payloads.
6. An **AI API & Integration Knowledge Base**: Scans OpenAPI definitions and PDF/Word manuals to query capabilities using natural language.

---

## 3. High-Level Hub-and-Spoke Topology

The entire solution is split into two secure executables cooperating across a secure boundary.

### 3.1. Topology Flow Map
```mermaid
graph TD
    %% Styling
    classDef main fill:#003366,stroke:#ffffff,stroke-width:2px,color:#ffffff;
    classDef ext fill:#f5f7fa,stroke:#b2c2d1,stroke-width:1px,color:#1e293b;
    classDef hub fill:#e0f2fe,stroke:#38bdf8,stroke-width:2px,color:#0369a1;
    classDef spoke fill:#f0fdf4,stroke:#4ade80,stroke-width:2px,color:#166534;

    %% Nodes
    A[Cloudfy B2B Ecommerce platform]:::main
    
    subgraph Central Azure Environment
        B[Cloudfy Integration Hub - Azure App Service]:::hub
        C[Azure SQL Database]:::hub
        D[Vector Store / Qdrant Cloud]:::hub
    end
    
    subgraph Customer Windows Server - Local Network
        E[ERP Client Agent - Windows Service]:::spoke
        F[ERP Local Database / SQL Server]:::spoke
        G[ERP SDK Local Client DLLs]:::spoke
    end

    %% Connections
    E -->|1. Direct SQL / SDK Queries| F
    E -->|1. COM SDK Calls| G
    E -->|2. Outbound Secure HTTPS Sync| B
    B <-->|3. Relational Queries| C
    B <-->|3. Vector Embeddings Sync| D
    B -->|4. Push Draft Orders| A
```

### 3.2. Azure Cloud Deployment Architecture
This diagram defines the Azure cloud services mapping:

```mermaid
graph TB
    %% Styling Definitions
    classDef azure fill:#e0f2fe,stroke:#0284c7,stroke-width:2px,color:#0c4a6e;
    classDef extern fill:#fff7ed,stroke:#ea580c,stroke-width:1px,color:#7c2d12;
    classDef db fill:#faf5ff,stroke:#8b5cf6,stroke-width:2px,color:#4c1d95;
    classDef secure fill:#f0fdf4,stroke:#16a34a,stroke-width:2px,color:#14532d;

    %% --- ON-PREMISE BOUNDARY ---
    subgraph "ON-PREMISE INFRASTRUCTURE"
        WinAgent["Windows Client Agent <br> (Local Windows Server)"]:::extern
    end

    %% --- AZURE TRUST BOUNDARY ---
    subgraph "MICROSOFT AZURE CLOUD ENVIRONMENT"
        
        %% Gateway API Host
        AppService["Azure App Service <br> (CloudfyAiIntegration.GatewayApi)"]:::azure
        
        %% Databases
        subgraph "Azure Storage & Database Tier"
            AzureSQL[("Azure SQL Database <br> (Multi-tenant relational store)")]:::db
            BlobStorage[("Azure Blob Storage <br> (Ingested POs & Swagger files)")]:::db
        end

        %% Security & Identity
        KeyVault["Azure Key Vault <br> (API keys, connection strings)"]:::secure
        AppInsights["Azure Application Insights <br> (Telemetry & Logging)"]:::secure

    end

    %% --- THIRD-PARTY CLOUD INTEGRATIONS ---
    subgraph "EXTERNAL SERVICE PROVIDERS"
        VectorDB[("Vector Database <br> (Qdrant / Pinecone Cloud)")]:::db
        LLMEngine["Cloud AI Engine <br> (Azure OpenAI / Gemini Cloud API)"]:::azure
        CloudfyAPI["Cloudfy B2B Ecommerce <br> REST API Endpoint"]:::extern
    end

    %% --- COMPONENT FLOW INTERACTIONS ---
    
    %% Client to Hub
    WinAgent -->|1. Transmits Standard JSON (Outbound HTTPS)| AppService
    
    %% Hub Secret Retrieval
    AppService <-->|2. Retrieve connection tokens & salts| KeyVault
    
    %% Relational reads/writes
    AppService <-->|3. Manage tenants, configurations, mapping rules, & logs| AzureSQL
    
    %% Blob storage ingestion
    AppService -->|4. Save uploaded raw PDF/Word PO files| BlobStorage
    
    %% AI and Embedding Queries
    AppService <-->|5. Index and search semantic specifications| VectorDB
    AppService <-->|6. Multimodal visual PO parsing & RAG Copilot queries| LLMEngine
    
    %% Telemetry
    AppService -->|7. Push performance traces & logs| AppInsights
    
    %% Cloudfy Push
    AppService -->|8. Push approved B2B draft orders (Secure REST API)| CloudfyAPI
```


---

## 4. ERP Plugin Architecture Specification

To allow hot-swapping or configuring distinct ERP backends per deployment, we define a standard contract assembly `CloudfyAiIntegration.Core.Erp` loaded by the on-premise **Windows Client Agent**.

### 4.1. The `IERPConnector` Contract
All ERP plugins must implement this core interface:

```csharp
namespace CloudfyAiIntegration.Core.Erp;

public interface IERPConnector
{
    string ProviderName { get; }

    Task<CustomerPricingInfo> GetCustomerPricingAsync(string customerId, string sku, CancellationToken ct = default);

    Task<InventoryStatus> GetInventoryStatusAsync(string sku, CancellationToken ct = default);

    Task<OrderDetails> GetOrderDetailsAsync(string orderId, CancellationToken ct = default);

    Task<IEnumerable<InvoiceInfo>> GetOutstandingInvoicesAsync(string customerId, CancellationToken ct = default);
}
```

### 4.2. Supported Local Connection Modalities
To implement the core interface, plugins running inside the **Windows Client Agent** choose the appropriate base class from `CloudfyAiIntegration.Infrastructure` based on their connection needs:

1. **`SqlDirectConnectorBase` (Direct SQL Connection)**: Wraps a read-only Microsoft SQL Server connection pool using Dapper.
2. **`SdkConnectorBase` (ERP SDK COM Isolation)**: Standardizes resource disposal wrappers for legacy COM/native SDKs to protect host process memory stability.
3. **`ApiConnectorBase` (REST/SOAP Client)**: Houses a rate-limiting, Polly-backed HttpClient wrapper with automatic token refreshments.

---

## 5. Key Functional Features

### 5.1. Intelligent Purchase Order (PO) Processing
B2B buyers frequently send purchase orders via email or upload raw PDF files instead of entering them line-by-line. This module uses Vision-enabled LLMs (Multimodal) to extract data and match it to active Cloudfy catalogs. 

While Fuzzy Matching Algorithms are utilized to mapping parsed items automatically, all matched items are subject to a **strict human-in-the-loop approval workflow**. An ingestion queue flags any mismatch or low-confidence SKU mapping (under **95%**) for manual review. Managers can visually override SKUs, adjust quantities, and approve POs through the visual administrator console prior to draft order insertion.

### 5.2. Autonomous B2B Buyer Copilot (AI Chatbot)
A highly customized, RAG-enabled (Retrieval-Augmented Generation) chat interface embedded in the Cloudfy Customer Portal.

### 5.3. Semantic Catalog Search & Recommendations
B2B catalogs can span hundreds of thousands of complex technical parts, making traditional keyword search highly ineffective.

### 5.4. Catalog Enrichment & Multilingual SEO Engine
Empowers merchant catalog administrators to generate high-quality product assets instantly.

### 5.5. Dynamic ERP-to-Cloudfy Field Mapping Dashboard
Allows catalog integrators to view raw ERP payload samples and interactively map their paths (JSONPath or direct properties) to required Cloudfy fields. Includes a **simple query builder** to evaluate conditions and transform values in real-time.

### 5.6. AI API & Integration Knowledge Base (Swagger & Document Ingestion)
Allows catalog administrators or engineers to upload extensive OpenAPI/Swagger `.json` or `.yaml` specifications of their active custom ERP installations or third-party web services. In addition, users can upload unstructured technical manuals (PDFs, Word documents, Markdown guides). 

Integrates a custom Semantic Retrieval Indexing (RAG) system with a visual technical portal, allowing engineers to query: *"What are the credit limit query parameters and does the guide specify any limits on it?"* or *"Generate a C# mock object for the invoice payload, adhering to the size limit on page 24 of the guide."* in natural language.

---

## 6. System Interface & API Mappings

The integration relies on bidirectional communications. The core APIs, database DDLs, and base classes are defined in [Cloudfy_AI_Integration_Detailed_Design.md](file:///c:/Users/Ian.Brown/Documents/antigravity2/Cloudfy_AI_Integration_Detailed_Design.md).

---

## 7. Non-Functional & Security Requirements

1. **Role-Based Access Control & Segregation**: Under no circumstances should Customer A's RAG context have access to Customer B's order history.
2. **ERP Integrity & Firewall Isolation**: Direct SQL database connectors must be configured as strictly **Read-Only** on the SQL Server platform. The Windows Client Agent must only make outbound connections to the Azure Hub, leaving internal enterprise firewall policies secure.

---

## 8. Implementation Phases & Timeline

```mermaid
gantt
    title Cloudfy AI Integration Roadmap (.NET 8)
    dateFormat  YYYY-MM-DD
    section Phase 1: Foundation
    Create .NET 8 Solution & Contracts      :a1, 2026-06-01, 7d
    Cloudfy Webhook Sync & Dynamic Loader    :a2, after a1, 10d
    section Phase 2: Mapping & Knowledge Base
    Mock ERP & Dynamic Field Mapper Engine   :b1, 2026-06-18, 14d
    AI Swagger & Technical Document Explorer :b2, after b1, 14d
    section Phase 3: Core AI Engines
    PO Multi-modal Ingestion & Matching      :c1, 2026-07-16, 14d
    Copilot Semantic Kernel / RAG Service   :c2, after c1, 10d
    section Phase 4: Production
    System Testing & Penetration Audit      :d1, 2026-08-09, 10d
    Deploy to Production                    :d2, after d1, 5d
```

---

## 9. Open Questions & Technical Design Decisions

Please review the open questions detailed in [Cloudfy_AI_Integration_Detailed_Design.md#10-open-design-trade-offs](file:///c:/Users/Ian.Brown/Documents/antigravity2/Cloudfy_AI_Integration_Detailed_Design.md#10-open-design-trade-offs).

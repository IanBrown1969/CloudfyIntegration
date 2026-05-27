# Cloudfy AI Integration: Detailed Architectural Design Document

## 1. Document Context & Overview
This document serves as the **Detailed Architectural Design** for the Cloudfy AI Integration suite built on .NET 8. It complements the high-level specification by providing developer-level detail on our **Hybrid Hub-and-Spoke Architecture**, consisting of a central **Azure Integration Hub** and on-premise **Windows Client Agents** running customized **ERP Plugins**.

---

## 2. Hybrid Hub-and-Spoke System Architecture

To guarantee maximum database security, legacy COM SDK compatibility, and network isolation, the integration is decoupled into two separate, secure executables.

```
       [ CUSTOMER WINDOWS SERVER (On-Premise) ]              [ AZURE INTEGRATION PLATFORM ]
┌─────────────────────────────────────────────────────┐     ┌────────────────────────────────┐
│  ┌─────────────────┐                                │     │                                │
│  │   Customer DB    │ (Method 1: Direct MS SQL)     │     │                                │
│  └────────┬────────┘                                │     │                                │
│           │                                         │     │                                │
│           ▼                                         │     │                                │
│  ┌─────────────────┐                                │     │   Cloudfy Integration Hub      │
│  │ ERP Client Agent│ (Win Service / App)            │     │    (Azure App Service)         │
│  │                 │                                │     │                                │
│  │ ┌─────────────┐ │                                │     │                                │
│  │ │ ERP Plugin  │ │ (NetSuite, SAP, Dynamics DLLs) │     │                                │
│  │ └─────────────┘ │                                │     │                                │
│  │                 ├────────────────────────────────┼────►│  • AI Multimodal Ingestion     │
│  │ ┌─────────────┐ │  Secure Outbound HTTPS Sync    │     │  • Semantic Search / Vector DB │
│  │ │ Mapping &   │ │  (No inbound open firewalls)   │     │  • Microsoft Semantic Kernel   │
│  │ │ Qy Builder  │ │                                │     │                                │
│  │ └─────────────┘ │                                │     │               │                │
│  └─────────────────┘                                │     └───────────────┼────────────────┘
└─────────────────────────────────────────────────────┘                     │
                                                                            ▼ (Secure HTTPS REST)
                                                            ┌────────────────────────────────┐
                                                            │  Cloudfy B2B Ecommerce API     │
                                                            └────────────────────────────────┘
```

### 2.1. Central Azure Integration Hub (Cloudfy Integration Hub)
Exposes endpoint receivers to ingest structured, normalized payloads from various remote Client Agents, orchestrates high-performance vector databases, executes multimodal LLM extraction, and securely interacts with Cloudfy B2B Ecommerce REST APIs.
*   **Hosting**: Azure App Service (.NET 8 runtime).
*   **Storage**: Azure SQL Database (multi-tenant tenant metadata, PO ingestion logs, and mapping configurations) + Vector DB (Qdrant / Pinecone) for semantic product searches.
*   **Security Boundary**: Exposes a secure, JWT-authenticated API interface to Client Agents. It has no direct access to on-premise ERP databases, eliminating firewall exposure risks.

### 2.3. Azure Cloud Deployment Architecture

This diagram illustrates how all Azure resources, database entities, key vaults, and external APIs interact under production loads.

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

### 2.4. On-Premise Client Agent (Windows Client Agent)
Installed directly on the merchant's secure internal Windows Server. It bridges on-premise data sources with the cloud platform.
*   **Hosting**: Windows Service or Console Application (.NET 8 runtime).
*   **Dynamic Plugin Loading**: Scans its local `/plugins` directory at startup and loads the target compiled `IERPConnector` library.
*   **Connection Protocols**: Connects to the local ERP database or local ERP instances using the configured Method:
    1. **Direct SQL**: Reads local SQL Server databases safely behind the local LAN.
    2. **ERP SDK**: Interfaces directly with proprietary SDK client wrappers (e.g. SAP DI COM dll) locally without cloud network latency or marshaling hazards.
    3. **Local API**: Queries internal REST or SOAP microservices.
*   **Security Boundary**: Only establishes **outbound** connections to the Azure Hub. Inbound ports do not need to be opened on the corporate firewall.

---


## 3. ERP Connection Methodologies & Local Plugin Infrastructure

Within the on-premise **Windows Client Agent**, the active **ERP Plugin** utilizes base helpers defined in the infrastructure layer to pull data securely.

### 3.1. Method 1: Direct MS SQL Server Connection
Highly common for legacy, on-premise ERP platforms. The infrastructure layer provides a resilient, Dapper-backed connection wrapper executing local queries.

*   **Technology**: `Microsoft.Data.SqlClient` + `Dapper`
*   **Security Principle**: Read-only connection pools. Direct SQL execution is strictly read-only. All transactional operations must write back through Cloudfy APIs.

---

### 3.2. Method 2: ERP SDK Connection
Utilized for ERPs that enforce proprietary Software Development Kits to interact with business logic (e.g. SAP DI API or Microsoft Dynamics local client wrappers).

*   **Isolation Guardrail**: Many legacy ERP SDKs rely on COM objects or native unmanaged 32-bit/64-bit DLLs.
*   **Architectural Guardrail**: COM SDK plugins are loaded in our isolated `PluginLoadContext` with wrappers that marshal unmanaged memory and invoke `Marshal.ReleaseComObject()` inside an `IDisposable` lifecycle.

---

### 3.3. Method 3: REST/SOAP API Endpoints
Used for modern cloud-native ERPs (e.g., NetSuite RESTlets, SAP Service Layer, or Microsoft Dynamics 365 OData APIs).

*   **Technology**: `HttpClient` + `Polly`
*   **Resilience & Rate-Limiting**: The infrastructure layer configures a custom HTTP Message Handler backed by Polly to handle Rate Limits (`429`), transient errors (`503`), and automatic OAuth2 token refreshment.

---

## 4. AI API & Integration Knowledge Base (Swagger & Document Ingestion)

B2B e-commerce integrations demand deep analysis of custom API specifications and prose documentation manuals. 

The Azure Hub incorporates a unified **AI API & Integration Knowledge Base** that combines OpenAPI/Swagger parsing with a **Document RAG Ingestion Pipeline**. This allows engineers and administrators to cross-reference specifications and written manuals in natural language.

```
  [Swagger Spec (JSON/YAML)]               [Manual Documents (PDF/DOCX/MD)]
              │                                           │
              ▼                                           ▼
   ┌──────────────────────┐                    ┌──────────────────────┐
   │ Microsoft.OpenApi    │                    │ Text Ingestion       │
   │  Specification      │                    │ (PdfPig / DocX)      │
   │  Parser             │                    │ Engine               │
   └──────────┬───────────┘                    └──────────┬───────────┘
              │                                           │
              └─────────────────────┬─────────────────────┘
                                    │
                                    ▼ (Vector Chunking & Embedding Generation)
                       ┌─────────────────────────┐
                       │ Hybrid Vector Indexer   ├─◄── [Qdrant / Pinecone Store]
                       └────────────┬────────────┘
                                    │
                                    ▼ (Cross-Reference Q&A Prompt Engine)
                       ┌─────────────────────────┐
                       │ AI Technical Copilot    ├─◄── "Does SAP support credit limits
                       └─────────────────────────┘     on invoice #A, per page 14 of
                                                       the billing guide?"
```

### 4.1. Database Schema Extension
We introduce tables in the Azure Hub Database to house both structural Swagger files and prose manual documents.

```sql
CREATE TABLE swagger_definitions (
    definition_id UUID PRIMARY KEY DEFAULT gen_random_uuid(),
    tenant_id UUID NOT NULL REFERENCES tenants(tenant_id) ON DELETE CASCADE,
    api_name VARCHAR(150) NOT NULL,
    version VARCHAR(50) NOT NULL,
    raw_spec_content TEXT NOT NULL,
    created_at TIMESTAMP WITH TIME ZONE DEFAULT CURRENT_TIMESTAMP,
    updated_at TIMESTAMP WITH TIME ZONE DEFAULT CURRENT_TIMESTAMP
);

CREATE TABLE technical_documents (
    document_id UUID PRIMARY KEY DEFAULT gen_random_uuid(),
    tenant_id UUID NOT NULL REFERENCES tenants(tenant_id) ON DELETE CASCADE,
    file_name VARCHAR(255) NOT NULL,
    file_type VARCHAR(50) NOT NULL,
    raw_text_content TEXT NOT NULL,
    created_at TIMESTAMP WITH TIME ZONE DEFAULT CURRENT_TIMESTAMP,
    updated_at TIMESTAMP WITH TIME ZONE DEFAULT CURRENT_TIMESTAMP
);
```

---

## 5. Dynamic Field Mapping & Query Transformation Engine

B2B merchants use highly customized ERP installations with bespoke database fields. To avoid hardcoding field mappings per client, this module establishes a **Visual Field Mapping and Query Builder** dashboard. This interface lets administrators dynamically map schemas and write transformation queries that run in real-time.

```
       [Raw ERP Data Source]
                 │
                 ▼ (JSON / Object payload)
     ┌───────────────────────┐
     │  ERP Plugin Output    │  (e.g., custitem_sku, price_tier_a)
     └───────────┬───────────┘
                 │
                 ▼ (Applies Mapping Configuration)
     ┌───────────────────────┐
     │  C# SchemaMapper      ├─◄─ [Mapping & Query Rules JSON]
     └───────────┬───────────┘
                 │
                 ▼ (Transformed Standard Schema)
     ┌───────────────────────┐
     │  Cloudfy Target Schema│  (e.g., sku, unitPrice)
     └───────────────────────┘
```

### 5.1. Database Extension: `field_mappings` Table
We introduce a dedicated relational table to persist tenant-specific, entity-specific mapping rules.

```sql
CREATE TABLE field_mappings (
    mapping_id UUID PRIMARY KEY DEFAULT gen_random_uuid(),
    tenant_id UUID NOT NULL REFERENCES tenants(tenant_id) ON DELETE CASCADE,
    target_entity VARCHAR(100) NOT NULL, -- 'Product', 'Order', 'Customer', 'Invoice'
    source_schema_preview TEXT, -- Cached raw JSON preview sample from active ERP
    mapping_rules_json TEXT NOT NULL, -- Serialized Mapping Configuration JSON
    created_at TIMESTAMP WITH TIME ZONE DEFAULT CURRENT_TIMESTAMP,
    updated_at TIMESTAMP WITH TIME ZONE DEFAULT CURRENT_TIMESTAMP,
    CONSTRAINT uniq_tenant_entity UNIQUE (tenant_id, target_entity)
);
```

---

## 6. AI Copilot & Semantic Kernel Orchestration Design

To build the autonomous B2B Buyer Copilot, we will utilize **Microsoft Semantic Kernel**. This framework integrates our LLM with native C# operations (ERP plugins, Cloudfy APIs) through a unified kernel instance.

```mermaid
graph TD
    UserQuery[User Chat Input] --> Kernel[Semantic Kernel Orchestrator]
    Kernel --> Router{Prompt Intent Analyzer}
    
    Router -->|Intent: Invoices/Orders| ErpPlugin[Native ERP Connector Plugin]
    Router -->|Intent: Product Specs| RagPlugin[Semantic Search / RAG Plugin]
    Router -->|Intent: Modify Cart| CartPlugin[Cloudfy Cart Plugin]
    
    ErpPlugin -->|Calls| IERPConnector[Active ERP Provider dll]
    RagPlugin -->|Queries| VectorDB[Vector Search API]
    CartPlugin -->|Invokes| CloudfyAPI[Cloudfy REST API]
```

---

## 7. Intelligent PO Parser Ingestion Pipeline

$$\text{Final Score} = (w_1 \cdot \text{Vector Cosine Sim}) + (w_2 \cdot \text{Levenshtein Sim}) + (w_3 \cdot \text{Jaro-Winkler Sim})$$

Where:
*   $w_1 = 0.50$ (Dense vector similarity weighting)
*   $w_2 = 0.25$ (Character edit distance weighting for exact codes)
*   $w_3 = 0.25$ (Prefix/suffix match weighting for sub-assemblies)

### 7.1. Human-in-the-Loop Validation & Approvals (Critical B2B Workflow)
Although the fuzzy matching algorithm calculates structural match confidence scores, automated ingestion into live e-commerce databases is prone to edge-case errors. To prevent incorrect order creation, the ingestion pipeline enforces strict user review checkpoints:

```
[PO Parsing Complete]
         │
         ▼ (Evaluates confidence scores for all items)
┌─────────────────────────────────────────────────────────────┐
│ Are all SKU match confidences >= 95% AND pricing correct?   │
└────────┬───────────────────────────────────────────┬────────┘
         │                                           │
     [Yes]                                       [No]
         │                                           │
         ▼                                           ▼
┌─────────────────────────────┐             ┌────────────────────────────────┐
│   Auto-Create Draft Order   │             │ Flag PO Job for Manual Review  │
│ (Audit logged as Auto-Sync) │             │ (Notify Sales Administration)  │
└─────────────────────────────┘             └────────────────┬───────────────┘
                                                             │
                                                             ▼ (Visual Admin Mapping Screen)
                                            ┌────────────────────────────────┐
                                            │ Admin Reviews Fuzzy Mappings,  │
                                            │ Resolves Errors, Overrides Qty,│
                                            │ and Manually Approves the Job  │
                                            └────────────────┬───────────────┘
                                                             │
                                                             ▼
                                            ┌────────────────────────────────┐
                                            │ Call Cloudfy REST API to create│
                                            │ the approved draft order.      │
                                            └────────────────────────────────┘
```

#### Ingestion Status Lifecycle:
1. **`Unprocessed`**: Raw PO file received and queue job created.
2. **`Processing`**: Multimodal LLM parses the file, calculates hybrid scores, and retrieves ERP verification.
3. **`NeedsReview`**: Triggered if any item’s SKU matching confidence falls below **95%**, or if a price mismatch is discovered against custom ERP buyer contracts.
4. **`Approved`**: A human reviewer has manually accepted or corrected the proposed field/SKU mappings via the gateway administration screen.
5. **`Completed`**: The draft order has been successfully pushed to Cloudfy.
6. **`Failed`**: Extraction or execution failed due to system exceptions.

---

## 8. Database Schema Design (AI Gateway Internal Store)

```mermaid
erDiagram
    TENANTS {
        uuid tenant_id PK
        string company_name
        string active_erp_provider
        string cloudfy_api_endpoint
        boolean is_active
        timestamp created_at
    }
    ERP_CONFIGS {
        uuid config_id PK
        uuid tenant_id FK
        string setting_key
        string encrypted_setting_value
        timestamp updated_at
    }
    FIELD_MAPPINGS {
        uuid mapping_id PK
        uuid tenant_id FK
        string target_entity
        string source_schema_preview
        string mapping_rules_json
        timestamp created_at
    }
    SWAGGER_DEFINITIONS {
        uuid definition_id PK
        uuid tenant_id FK
        string api_name
        string version
        string raw_spec_content
        timestamp created_at
    }
    TECHNICAL_DOCUMENTS {
        uuid document_id PK
        uuid tenant_id FK
        string file_name
        string file_type
        string raw_text_content
        timestamp created_at
    }
    PO_JOBS {
        uuid job_id PK
        uuid tenant_id FK
        string original_filename
        string status
        string raw_json_extraction
        string cloudfy_draft_order_id
        timestamp processed_at
    }
    PO_ITEMS {
        uuid item_id PK
        uuid job_id FK
        string po_line_sku
        string mapped_sku
        int quantity
        decimal po_unit_price
        decimal erp_valid_price
        double match_confidence
    }

    TENANTS ||--o{ ERP_CONFIGS : configures
    TENANTS ||--o{ FIELD_MAPPINGS : maps
    TENANTS ||--o{ SWAGGER_DEFINITIONS : documents
    TENANTS ||--o{ TECHNICAL_DOCUMENTS : logs
    TENANTS ||--o{ PO_JOBS : executes
    PO_JOBS ||--o{ PO_ITEMS : contains
```

### SQL DDL Specification

```sql
CREATE TABLE tenants (
    tenant_id UUID PRIMARY KEY DEFAULT gen_random_uuid(),
    company_name VARCHAR(255) NOT NULL,
    active_erp_provider VARCHAR(50) NOT NULL DEFAULT 'Mock',
    cloudfy_api_endpoint VARCHAR(512) NOT NULL,
    is_active BOOLEAN NOT NULL DEFAULT TRUE,
    created_at TIMESTAMP WITH TIME ZONE DEFAULT CURRENT_TIMESTAMP
);

CREATE TABLE erp_configs (
    config_id UUID PRIMARY KEY DEFAULT gen_random_uuid(),
    tenant_id UUID NOT NULL REFERENCES tenants(tenant_id) ON DELETE CASCADE,
    setting_key VARCHAR(100) NOT NULL,
    encrypted_setting_value TEXT NOT NULL,
    updated_at TIMESTAMP WITH TIME ZONE DEFAULT CURRENT_TIMESTAMP
);

CREATE TABLE field_mappings (
    mapping_id UUID PRIMARY KEY DEFAULT gen_random_uuid(),
    tenant_id UUID NOT NULL REFERENCES tenants(tenant_id) ON DELETE CASCADE,
    target_entity VARCHAR(100) NOT NULL,
    source_schema_preview TEXT,
    mapping_rules_json TEXT NOT NULL,
    created_at TIMESTAMP WITH TIME ZONE DEFAULT CURRENT_TIMESTAMP,
    updated_at TIMESTAMP WITH TIME ZONE DEFAULT CURRENT_TIMESTAMP,
    CONSTRAINT uniq_tenant_entity UNIQUE (tenant_id, target_entity)
);

CREATE TABLE swagger_definitions (
    definition_id UUID PRIMARY KEY DEFAULT gen_random_uuid(),
    tenant_id UUID NOT NULL REFERENCES tenants(tenant_id) ON DELETE CASCADE,
    api_name VARCHAR(150) NOT NULL,
    version VARCHAR(50) NOT NULL,
    raw_spec_content TEXT NOT NULL,
    created_at TIMESTAMP WITH TIME ZONE DEFAULT CURRENT_TIMESTAMP,
    updated_at TIMESTAMP WITH TIME ZONE DEFAULT CURRENT_TIMESTAMP
);

CREATE TABLE technical_documents (
    document_id UUID PRIMARY KEY DEFAULT gen_random_uuid(),
    tenant_id UUID NOT NULL REFERENCES tenants(tenant_id) ON DELETE CASCADE,
    file_name VARCHAR(255) NOT NULL,
    file_type VARCHAR(50) NOT NULL,
    raw_text_content TEXT NOT NULL,
    created_at TIMESTAMP WITH TIME ZONE DEFAULT CURRENT_TIMESTAMP,
    updated_at TIMESTAMP WITH TIME ZONE DEFAULT CURRENT_TIMESTAMP
);

CREATE TABLE po_jobs (
    job_id UUID PRIMARY KEY DEFAULT gen_random_uuid(),
    tenant_id UUID NOT NULL REFERENCES tenants(tenant_id) ON DELETE CASCADE,
    original_filename VARCHAR(255) NOT NULL,
    status VARCHAR(50) NOT NULL,
    raw_json_extraction TEXT,
    cloudfy_draft_order_id VARCHAR(100),
    processed_at TIMESTAMP WITH TIME ZONE DEFAULT CURRENT_TIMESTAMP
);

CREATE TABLE po_items (
    item_id UUID PRIMARY KEY DEFAULT gen_random_uuid(),
    job_id UUID NOT NULL REFERENCES po_jobs(job_id) ON DELETE CASCADE,
    po_line_sku VARCHAR(100) NOT NULL,
    mapped_sku VARCHAR(100),
    quantity INTEGER NOT NULL,
    po_unit_price DECIMAL(18, 4) NOT NULL,
    erp_valid_price DECIMAL(18, 4),
    match_confidence DOUBLE PRECISION NOT NULL
);
```

---

## 9. Webhook Integration Details

### 9.1. Product Price Webhook (ERP to Gateway)
Fires when customer-tier pricing changes, signaling the gateway to invalidate its cache layer.

---

## 10. SOLID Principles Compliance & Architectural Testing Specification

To guarantee that the codebase remains maintainable, testable, and robust as new customer ERP plugins are developed, the system strictly enforces **SOLID Principles**. Furthermore, we introduce **Architectural Unit Tests** inside `CloudfyAiIntegration.UnitTests` that run during our CI/CD pipelines to programmatically assert and verify that these principles are followed in C#.

### 10.1. SOLID Adherence Mapping

| Principle | Architectural Implementation | Verification Method in Unit Tests |
| :--- | :--- | :--- |
| **S**ingle Responsibility | Core engines (RAG, PO Ingestion, Mapping) reside in independent services. Local agents handle database queries and transmit them; the cloud Hub handles AI and Cloudfy routing. | Reflection tests verifying that `GatewayApi` controllers and `ClientAgent` runners have no direct references to SQL parsing or deep LLM tokenizing classes. |
| **O**pen / Closed | The central Azure Hub and local Client Agent are **closed** to edits when introducing new ERPs. The system is **open** to extension via the `/plugins` assembly loader. | Tests asserting that new ERPs are added strictly by adding `.dll` modules implementing `IERPConnector` without modifying host Program startup files. |
| **L**iskov Substitution | Any concrete implementation of `IERPConnector` (e.g. `SapConnector`, `NetSuiteConnector`, `MockConnector`) can be dynamically loaded and substituted without altering the Client Agent's run cycles. | Interface-specific contract tests running identical mock operations across all loaded plugin instances to assert consistent exception throwing and response structures. |
| **I**nterface Segregation | We define granular, focused interfaces for separate integration needs (e.g. dividing catalog synchronizations from ordering pipelines if an ERP only supports read-only inventory checks). | Reflection tests confirming that no interface has bloated methods, enforcing client assemblies to implement unused methods. |
| **D**ependency Inversion | Business orchestrators depend strictly on the abstract `IERPConnector` interface, never on concrete implementations like `SapConnector`. Concrete plugins are injected dynamically at runtime via DI. | Reflection analysis on core constructors asserting that no concrete connector implementation is passed as a constructor parameter. |

### 10.2. C# Architectural Testing Implementation
To verify that these architectural boundaries are not violated by developers, we utilize reflection-based unit tests inside our test runner:

```csharp
using System;
using System.Linq;
using System.Reflection;
using Xunit;
using CloudfyAiIntegration.Core;

namespace CloudfyAiIntegration.UnitTests.Architecture;

public class ArchitectureComplianceTests
{
    private static readonly Assembly CoreAssembly = typeof(IERPConnector).Assembly;
    
    // We dynamically load other assemblies to inspect references
    private static readonly Assembly ClientAssembly = Assembly.Load("CloudfyAiIntegration.ClientAgent");

    [Fact]
    public void ClientAgent_Should_Not_Depend_On_Concrete_ERP_Implementations()
    {
        // Enforces: Dependency Inversion (D)
        // The Client Agent must interact with ERPs strictly through IERPConnector abstraction,
        // and must never reference any specific ERP plugin class (SAP, NetSuite) directly.

        var forbiddenNamespaces = new[]
        {
            "CloudfyAiIntegration.Erp.NetSuite",
            "CloudfyAiIntegration.Erp.Sap",
            "CloudfyAiIntegration.Erp.Dynamics"
        };

        var referencedAssemblies = ClientAssembly.GetReferencedAssemblies();

        foreach (var assemblyRef in referencedAssemblies)
        {
            Assert.False(
                forbiddenNamespaces.Any(ns => assemblyRef.Name.Equals(ns, StringComparison.OrdinalIgnoreCase)),
                $"Architecture Violation: ClientAgent directly references concrete ERP package {assemblyRef.Name}. All ERPs must be loaded dynamically at runtime."
            );
        }
    }

    [Fact]
    public void Constructors_In_ClientAgent_Must_Only_Depend_On_Abstractions()
    {
        // Enforces: Dependency Inversion (D)
        // Asserts that no constructor parameters in the core runner take concrete classes instead of interfaces.

        var runnerTypes = ClientAssembly.GetTypes()
            .Where(t => t.IsClass && !t.IsAbstract && t.Namespace != null && t.Namespace.Contains("Runners"));

        foreach (var type in runnerTypes)
        {
            var constructors = type.GetConstructors();
            foreach (var constructor in constructors)
            {
                var parameters = constructor.GetParameters();
                foreach (var param in parameters)
                {
                    // If parameter type is a class, it must not be one of our concrete integration services
                    if (param.ParameterType.IsClass && param.ParameterType.Assembly.FullName.Contains("CloudfyAiIntegration"))
                    {
                        Assert.Fail(
                            $"Architecture Violation: Constructor of '{type.FullName}' takes concrete dependency '{param.ParameterType.Name}' instead of an abstract interface."
                        );
                    }
                }
            }
        }
    }
}
```

---

## 11. Complete Component & Boundary Diagram

This comprehensive structural blueprint details how each independent module, interface, connection utility, database relation, and CI/CD validation test fits together across the network boundaries.

```mermaid
graph TB
    %% Styling Definitions
    classDef domain fill:#003366,stroke:#ffffff,stroke-width:2px,color:#ffffff;
    classDef infra fill:#f8fafc,stroke:#64748b,stroke-width:1px,color:#334155;
    classDef client fill:#f0fdf4,stroke:#16a34a,stroke-width:2px,color:#14532d;
    classDef hub fill:#e0f2fe,stroke:#0284c7,stroke-width:2px,color:#0c4a6e;
    classDef extern fill:#fff7ed,stroke:#ea580c,stroke-width:1px,color:#7c2d12;
    classDef test fill:#faf5ff,stroke:#9333ea,stroke-width:1px,color:#581c87;

    %% --- NETWORK BOUNDARY: CLIENT SERVER ---
    subgraph "ON-PREMISE SYSTEM BOUNDARY (Windows Server)"
        
        %% Client Executable
        subgraph "Client Runner Host (Windows Service)"
            C_Agent["CloudfyAiIntegration.ClientAgent.exe"]:::client
            C_Loader["PluginLoadContext (AssemblyLoadContext)"]:::client
            C_Mapper["SchemaMapper (Dynamic LINQ Field Mapper)"]:::client
        end

        %% Decoupled Plugins Folder
        subgraph "Plugins folder (/plugins)"
            P_NetSuite["CloudfyAiIntegration.Erp.NetSuite.dll"]:::client
            P_SAP["CloudfyAiIntegration.Erp.Sap.dll"]:::client
            P_Mock["CloudfyAiIntegration.Erp.Mock.dll"]:::client
        end

        %% Connection Bases (Infrastructure)
        subgraph "Infrastructure Base Connections"
            SQL_Base["SqlDirectConnectorBase (Dapper + SQL Client)"]:::infra
            SDK_Base["SdkConnectorBase (COM Marshal Wrapper)"]:::infra
            API_Base["ApiConnectorBase (Polly Resilient HTTP)"]:::infra
        end

        %% Legacy Local ERP Systems
        subgraph "Local Customer ERP Databases & API Ports"
            DB_SQL[("Microsoft SQL Server")]:::extern
            SDK_COM["ERP Native SDK DLLs (COM / COM+)"]:::extern
            API_Local["Local ERP HTTP Ports"]:::extern
        end

    end

    %% --- SECURE FIREWALL TRANSIT BOUNDARY ---
    Firewall[("🔒 CORPORATE FIREWALL <br> (Outbound Sync HTTPS / WSS Only)")]:::extern

    %% --- NETWORK BOUNDARY: AZURE CLOUD HUB ---
    subgraph "CENTRAL INTEGRATION HUB (Azure App Service)"

        %% Hub Web App
        subgraph "Azure App Service Host (Gateway API)"
            H_Web["CloudfyAiIntegration.GatewayApi.dll"]:::hub
            H_SK["Semantic Kernel Engine (LLM Orchestrator)"]:::hub
            H_PO["PO Ingestion Pipeline (Multimodal Vision Parser)"]:::hub
        end

        %% Central Azure Storage
        subgraph "Azure Central Databases & Indexes"
            DB_Azure[("Azure SQL Database")]:::hub
            Vec_Store[("Vector Index (Qdrant / Pinecone)")]:::hub
        end

    end

    %% --- EXTERNAL B2B TRANSACTION PLATFORM ---
    subgraph "CLOUD E-COMMERCE SERVICE"
        A_Cloudfy["Cloudfy B2B Ecommerce REST API"]:::extern
    end

    %% --- CI/CD PIPELINE ARCHITECTURAL CHECKS ---
    subgraph "QUALITY ENFORCEMENT BOUNDARY (CI/CD Pipeline)"
        T_Arch["ArchitectureComplianceTests (Reflection tests)"]:::test
    end

    %% --- DATA FLOWS AND BOUNDARY INTERSECTIONS ---
    
    %% Scaffolding connections
    C_Agent -->|Invokes at startup| C_Loader
    C_Loader -->|Loads compiled DLL| P_NetSuite
    C_Loader -->|Loads compiled DLL| P_SAP
    C_Loader -->|Loads compiled DLL| P_Mock
    
    %% Plugin implementation bindings
    P_NetSuite -.->|Implements| I_Connector("IERPConnector Interface"):::domain
    P_SAP -.->|Implements| I_Connector
    P_Mock -.->|Implements| I_Connector
    
    %% Connection bases inheritance
    P_NetSuite -->|Inherits| API_Base
    P_SAP -->|Inherits| SDK_Base
    P_Mock -->|Inherits| SQL_Base
    
    %% Target ERP query mappings
    SQL_Base -->|Direct SQL Queries| DB_SQL
    SDK_Base -->|Unmanaged DI API Calls| SDK_COM
    API_Base -->|REST / SOAP Calls| API_Local

    %% Client Schema transformation & transmission
    C_Agent -->|Retrieves raw payload| C_Mapper
    C_Mapper -->|Emits Standardized JSON| Firewall
    Firewall -->|Transmits outbound payload| H_Web

    %% Azure Hub Operations
    H_Web <-->|RAG Technical Discovery| H_SK
    H_Web <-->|Extracts unstructured PDFs| H_PO
    
    %% SQL and Vector bindings
    H_Web <-->|Read/Write Tenants, Logs, Mappings| DB_Azure
    H_Web <-->|Indexes Embeddings| Vec_Store
    
    %% Final Cloudfy Order Creation
    H_Web -->|Post Draft Orders| A_Cloudfy

    %% CI/CD SOLID Validation
    T_Arch -.->|Inspects namespaces & constructor signatures| C_Agent
    T_Arch -.->|Verifies decoupled boundary limits| I_Connector
```

---

## 12. Open Design Trade-Offs

Please review the open questions detailed in the specifications and task sheets.

# AWS service catalog

Generated from the pinned snapshots. A listing records a vendor key at that snapshot. Consult the consuming project's functional tests for operation support.

- floci: 2.5.0, captured 2026-11-30 (`53ebf2a18cc384337d4c7762c3bf1fc0faa3e5fd`)
- localstack-current: b80c165f1e991aed008b06b59ab83eb409f46f9f, captured 2026-11-30 (`3a14224523911e752f75f462ede9c2ad5a9e44ffbdaf18a97740c0e95fd3a65d`)
- localstack-legacy: 4.14.0, captured 2026-11-29

| Service ID | Enum | CLI name | Lifecycle | floci | localstack-current | localstack-legacy |
| --- | --- | --- | --- | --- | --- | --- |
| API Gateway | ApiGateway | apigateway | active | apigateway | apigateway (minimum plans: Hobby, Base) | apigateway |
| ApiGatewayV2 | ApiGatewayV2 | apigatewayv2 | active | apigatewayv2 | apigatewayv2 (minimum plans: Hobby, Base) | — |
| Kinesis | Kinesis | kinesis | active | kinesis | kinesis (minimum plans: Hobby) | kinesis |
| DynamoDB | DynamoDb | dynamodb | active | dynamodb | dynamodb (minimum plans: Hobby) | dynamodb |
| DynamoDB Streams | DynamoDbStreams | dynamodbstreams | active | dynamodb | dynamodbstreams (minimum plans: Hobby) | dynamodbstreams |
| Elasticsearch Service | ElasticSearch | es | active | — | es (minimum plans: Hobby) | es |
| OpenSearch | OpenSearch | opensearch | active | es | opensearch (minimum plans: Hobby) | opensearch |
| S3 | S3 | s3 | active | s3 | s3 (minimum plans: Hobby) | s3 |
| Firehose | Firehose | firehose | active | firehose | firehose (minimum plans: Hobby) | firehose |
| Lambda | Lambda | lambda | active | lambda | lambda (minimum plans: Hobby) | lambda |
| SNS | Sns | sns | active | sns | sns (minimum plans: Hobby) | sns |
| SQS | Sqs | sqs | active | sqs | sqs (minimum plans: Hobby) | sqs |
| Redshift | Redshift | redshift | active | redshift | redshift (minimum plans: Hobby, Ultimate) | redshift |
| Redshift Data | RedshiftData | redshift-data | active | redshift-data | redshift-data (minimum plans: Hobby, Ultimate) | — |
| SES | Ses | ses | active | email | ses (minimum plans: Hobby, Base) | ses |
| SESv2 | Sesv2 | sesv2 | active | email | sesv2 (minimum plans: Hobby, Base) | — |
| Route 53 | Route53 | route53 | active | route53 | route53 (minimum plans: Hobby) | route53 |
| Route53Resolver | Route53Resolver | route53resolver | active | route53resolver | route53resolver (minimum plans: Hobby) | route53resolver |
| Route 53 Domains | Route53Domains | route53domains | active | — | — | — |
| CloudFormation | CloudFormation | cloudformation | active | cloudformation | cloudformation (minimum plans: Hobby) | cloudformation |
| CloudWatch | CloudWatch | cloudwatch | active | monitoring | cloudwatch (minimum plans: Hobby) | cloudwatch |
| SSM | Ssm | ssm | active | ssm | ssm (minimum plans: Hobby) | ssm |
| Secrets Manager | SecretsManager | secretsmanager | active | secretsmanager | secretsmanager (minimum plans: Hobby) | secretsmanager |
| SFN | StepFunctions | stepfunctions | active | states | stepfunctions (minimum plans: Hobby) | stepfunctions |
| CloudWatch Logs | Logs | logs | active | logs | logs (minimum plans: Hobby) | logs |
| CloudWatch Events | Events | events | active | events | events (minimum plans: Hobby) | events |
| Elastic Load Balancing | Elb | elb | active | elb | elb (minimum plans: Base) | — |
| IoT | Iot | iot | active | iot | iot (minimum plans: Base) | — |
| IoT Wireless | IoTWireless | iotwireless | active | — | iotwireless (minimum plans: Ultimate) | — |
| IoT Data Plane | IoTDataPlane | iot-data | active | iotdata | iot-data (minimum plans: Ultimate) | — |
| IoT Jobs Data Plane | IoTJobsDataPlane | iot-jobs-data | active | iot | — | — |
| Cognito Identity Provider | CognitoIdp | cognito-idp | active | cognito-idp | cognito-idp (minimum plans: Base) | — |
| Cognito Identity | CognitoIdentity | cognito-identity | active | cognito-identity | cognito-identity (minimum plans: Base) | — |
| STS | Sts | sts | active | sts | sts (minimum plans: Hobby) | sts |
| IAM | Iam | iam | active | iam | iam (minimum plans: Hobby) | iam |
| RDS | Rds | rds | active | rds | rds (minimum plans: Base) | — |
| RDS Data | RdsData | rds-data | active | rds-data | rds-data (minimum plans: Base) | — |
| CloudSearch | CloudSearch | cloudsearch | active | — | — | — |
| SWF | Swf | swf | active | swf | swf (minimum plans: Hobby) | swf |
| EC2 | Ec2 | ec2 | active | ec2 | ec2 (minimum plans: Hobby) | ec2 |
| ElastiCache | ElastiCache | elasticache | active | elasticache | elasticache (minimum plans: Base) | — |
| KMS | Kms | kms | active | kms | kms (minimum plans: Hobby) | kms |
| EMR | Emr | emr | active | elasticmapreduce | emr (minimum plans: Ultimate) | — |
| ECS | Ecs | ecs | active | ecs | ecs (minimum plans: Base) | — |
| EKS | Eks | eks | active | eks | eks (minimum plans: Ultimate) | — |
| XRay | XRay | xray | active | xray | xray (minimum plans: Ultimate) | — |
| Elastic Beanstalk | ElasticBeanstalk | elasticbeanstalk | active | elasticbeanstalk | elasticbeanstalk (minimum plans: Ultimate) | — |
| AppSync | AppSync | appsync | active | appsync | appsync (minimum plans: Ultimate) | — |
| CloudFront | CloudFront | cloudfront | active | cloudfront | cloudfront (minimum plans: Base, Ultimate) | — |
| Athena | Athena | athena | active | athena | athena (minimum plans: Ultimate) | — |
| Glue | Glue | glue | active | glue | glue (minimum plans: Ultimate) | — |
| SageMaker | SageMaker | sagemaker | active | sagemaker | sagemaker (minimum plans: Ultimate) | — |
| SageMaker Runtime | SageMakerRuntime | sagemaker-runtime | active | sagemaker | sagemaker-runtime (minimum plans: Ultimate) | — |
| ECR | Ecr | ecr | active | ecr | ecr (minimum plans: Base) | — |
| CloudTrail | CloudTrail | cloudtrail | active | cloudtrail | cloudtrail (minimum plans: Ultimate) | — |
| Glacier | Glacier | glacier | active | — | glacier (minimum plans: Ultimate) | — |
| Batch | Batch | batch | active | batch | batch (minimum plans: Ultimate) | — |
| Organizations | Organizations | organizations | active | organizations | organizations (minimum plans: Ultimate) | — |
| Auto Scaling | AutoScaling | autoscaling | active | autoscaling | autoscaling (minimum plans: Base) | — |
| MediaStore | MediaStore | mediastore | active | — | — | — |
| MediaStore Data | MediaStoreData | mediastore-data | active | — | — | — |
| Transfer | Transfer | transfer | active | transfer | transfer (minimum plans: Ultimate) | — |
| ACM | Acm | acm | active | acm | acm (minimum plans: Hobby) | acm |
| CodeCommit | CodeCommit | codecommit | active | — | codecommit (minimum plans: Base) | — |
| Kinesis Analytics | KinesisAnalytics | kinesisanalytics | active | — | kinesisanalytics | — |
| Kinesis Analytics V2 | KinesisAnalyticsV2 | kinesisanalyticsv2 | active | kinesisanalytics | kinesisanalyticsv2 (minimum plans: Ultimate) | — |
| Amplify | Amplify | amplify | active | — | amplify (minimum plans: Ultimate) | — |
| Application Auto Scaling | ApplicationAutoscaling | application-autoscaling | active | application-autoscaling | application-autoscaling (minimum plans: Base) | — |
| Kafka | Kafka | kafka | active | kafka | kafka (minimum plans: Ultimate) | — |
| ApiGatewayManagementApi | ApiGatewayManagementApi | apigatewaymanagementapi | active | apigatewayv2 | apigatewaymanagementapi (minimum plans: Hobby, Base) | — |
| Timestream Query | TimeStreamQuery | timestream-query | active | — | timestream-query (minimum plans: Ultimate) | — |
| Timestream Write | TimeStreamWrite | timestream-write | active | — | timestream-write (minimum plans: Ultimate) | — |
| S3 Control | S3Control | s3control | active | — | s3control (minimum plans: Hobby) | s3control |
| Elastic Load Balancing v2 | ElbV2 | elbv2 | active | elasticloadbalancing | elbv2 (minimum plans: Base) | — |
| Support | Support | support | active | — | support (minimum plans: Hobby) | support |
| Neptune | Neptune | neptune | active | neptune | neptune (minimum plans: Ultimate) | — |
| DocDB | DocDb | docdb | active | docdb | docdb (minimum plans: Ultimate) | — |
| ServiceDiscovery | ServiceDiscovery | servicediscovery | active | servicediscovery | servicediscovery (minimum plans: Ultimate) | — |
| ServerlessApplicationRepository | ServerlessApplicationRepository | serverlessrepo | active | — | serverlessrepo (minimum plans: Ultimate) | — |
| AppConfig | AppConfig | appconfig | active | appconfig | appconfig (minimum plans: Base) | — |
| Cost Explorer | CostExplorer | ce | active | ce | ce (minimum plans: Ultimate) | — |
| MediaConvert | MediaConvert | mediaconvert | active | — | mediaconvert (minimum plans: Ultimate) | — |
| Resource Groups Tagging API | ResourceGroupsTaggingApi | resourcegroupstaggingapi | active | tagging | resourcegroupstaggingapi | resourcegroupstaggingapi |
| Resource Groups | ResourceGroups | resource-groups | active | resource-groups | resource-groups (minimum plans: Hobby) | resource-groups |
| EFS | Efs | efs | active | efs | efs (minimum plans: Ultimate) | — |
| Backup | Backup | backup | active | backup | backup (minimum plans: Ultimate) | — |
| LakeFormation | LakeFormation | lakeformation | active | lakeformation | lakeformation (minimum plans: Ultimate) | — |
| WAF | Waf | waf | active | — | — | — |
| WAFV2 | WafV2 | wafv2 | active | wafv2 | wafv2 (minimum plans: Ultimate) | — |
| Config Service | ConfigService | config | active | config | config (minimum plans: Hobby) | config |
| MWAA | Mwaa | mwaa | active | mwaa | mwaa (minimum plans: Ultimate) | — |
| EventBridge | EventBridge | events | active | events | events (minimum plans: Hobby) | events |
| fis | Fis | fis | active | fis | fis (minimum plans: Ultimate) | — |
| Marketplace Metering | MarketplaceMetering | meteringmarketplace | active | marketplace | — | — |
| Transcribe | Transcribe | transcribe | active | transcribe | transcribe (minimum plans: Hobby) | transcribe |
| mq | Mq | mq | active | mq | mq (minimum plans: Base) | — |
| EMR Serverless | EmrServerless | emr-serverless | active | emr-serverless | emr-serverless (minimum plans: Ultimate) | — |
| Appflow | Appflow | appflow | active | — | — | — |
| Keyspaces | Keyspaces | keyspaces | active | — | — | — |
| Scheduler | Scheduler | scheduler | active | scheduler | scheduler (minimum plans: Hobby) | scheduler |
| RAM | Ram | ram | active | ram | ram (minimum plans: Ultimate) | — |
| AppConfigData | AppConfigData | appconfigdata | active | appconfigdata | appconfigdata (minimum plans: Base) | — |
| Pinpoint | Pinpoint | pinpoint | active | — | — | — |
| Pipes | Pipes | pipes | active | pipes | pipes (minimum plans: Ultimate) | — |
| Account | Account | account | active | account | account (minimum plans: Ultimate) | — |
| ACM PCA | ACMPCA | acm-pca | active | — | acm-pca (minimum plans: Ultimate) | — |
| Bedrock | Bedrock | bedrock | active | bedrock | bedrock (minimum plans: Ultimate) | — |
| CloudControl | CloudControl | cloudcontrol | active | cloudcontrol | cloudcontrol (minimum plans: Hobby) | — |
| CodeBuild | CodeBuild | codebuild | active | codebuild | codebuild (minimum plans: Base) | — |
| CodeConnections | CodeConnections | codeconnections | active | — | codeconnections (minimum plans: Base) | — |
| CodeDeploy | CodeDeploy | codedeploy | active | codedeploy | codedeploy (minimum plans: Ultimate) | — |
| CodePipeline | CodePipeline | codepipeline | active | codepipeline | codepipeline (minimum plans: Ultimate) | — |
| MemoryDB | MemoryDb | memorydb | active | memorydb | memorydb (minimum plans: Ultimate) | — |
| Shield | Shield | shield | active | — | shield (minimum plans: Ultimate) | — |
| VerifiedPermissions | VerifiedPermissions | verifiedpermissions | active | verifiedpermissions | verifiedpermissions (minimum plans: Ultimate) | — |
| DSQL | Dsql | dsql | active | dsql | dsql | — |
| S3Tables | S3Tables | s3tables | active | s3tables | s3tables | — |
| Bedrock Runtime | BedrockRuntime | bedrock-runtime | active | bedrock-runtime | bedrock-runtime (minimum plans: Ultimate) | — |
| codeartifact | CodeArtifact | codeartifact | active | codeartifact | codeartifact (minimum plans: Base) | — |
| Database Migration Service | DatabaseMigrationService | dms | active | dms | dms (minimum plans: Ultimate) | — |
| identitystore | IdentityStore | identitystore | active | identitystore | identitystore (minimum plans: Ultimate) | — |
| ManagedBlockchain | ManagedBlockchain | managedblockchain | active | — | managedblockchain (minimum plans: Ultimate) | — |
| SSO Admin | SsoAdmin | sso-admin | active | sso | sso-admin (minimum plans: Ultimate) | — |
| Textract | Textract | textract | active | textract | textract (minimum plans: Ultimate) | — |
| Lambda Web | LambdaWeb | lambda-web | active | lambda | lambda-web (minimum plans: Hobby) | — |
| S3Files | S3Files | s3files | active | — | s3files (minimum plans: Ultimate) | — |
| AccessAnalyzer | AccessAnalyzer | accessanalyzer | active | access-analyzer | — | — |
| amp | Amp | amp | active | aps | — | — |
| AppIntegrations | AppIntegrations | appintegrations | active | app-integrations | — | — |
| BCM Data Exports | BcmDataExports | bcm-data-exports | active | bcm-data-exports | — | — |
| BCM Pricing Calculator | BcmPricingCalculator | bcm-pricing-calculator | active | bcm-pricing-calculator | — | — |
| Bedrock AgentCore | BedrockAgentCore | bedrock-agentcore | active | bedrock-agentcore | bedrock-agentcore | — |
| Bedrock AgentCore Control | BedrockAgentCoreControl | bedrock-agentcore-control | active | bedrock-agentcore-control | bedrock-agentcore-control | — |
| Budgets | Budgets | budgets | active | budgets | — | — |
| CloudFront KeyValueStore | CloudFrontKeyValueStore | cloudfront-keyvaluestore | active | cloudfront-keyvaluestore | cloudfront-keyvaluestore | — |
| CloudHSM V2 | CloudHSMV2 | cloudhsmv2 | active | cloudhsmv2 | — | — |
| CodeGuru Reviewer | CodeGuruReviewer | codeguru-reviewer | active | codeguru-reviewer | — | — |
| CodeStar connections | CodeStarConnections | codestar-connections | active | — | codestar-connections | — |
| Comprehend | Comprehend | comprehend | active | comprehend | — | — |
| Connect | Connect | connect | active | connect | — | — |
| ControlCatalog | ControlCatalog | controlcatalog | active | controlcatalog | — | — |
| ControlTower | ControlTower | controltower | active | controltower | — | — |
| Cost and Usage Report Service | CostAndUsageReportService | cur | active | cur | — | — |
| DataSync | DataSync | datasync | active | datasync | — | — |
| Detective | Detective | detective | active | detective | — | — |
| DLM | Dlm | dlm | active | dlm | — | — |
| EC2 Instance Connect | Ec2InstanceConnect | ec2-instance-connect | active | ec2-instance-connect | — | — |
| EKS Auth | EksAuth | eks-auth | active | — | eks-auth | — |
| EventBridgeV2 | EventBridgeV2 | eventbridgev2 | active | eventsv2 | eventbridgev2 (minimum plans: Ultimate) | — |
| Global Accelerator | GlobalAccelerator | globalaccelerator | active | globalaccelerator | — | — |
| GuardDuty | GuardDuty | guardduty | active | guardduty | — | — |
| Inspector2 | Inspector2 | inspector2 | active | inspector2 | — | — |
| Lambda Core | LambdaCore | lambda-core | active | lambda | lambda-core (minimum plans: Hobby) | — |
| Lambda Microvms | LambdaMicrovms | lambda-microvms | active | lambda | lambda-microvms (minimum plans: Base) | — |
| Lightsail | Lightsail | lightsail | active | lightsail | — | — |
| Macie2 | Macie2 | macie2 | active | macie2 | — | — |
| Marketplace Agreement | MarketplaceAgreement | marketplace-agreement | active | marketplace | — | — |
| Marketplace Catalog | MarketplaceCatalog | marketplace-catalog | active | marketplace | — | — |
| Marketplace Deployment | MarketplaceDeployment | marketplace-deployment | active | marketplace | — | — |
| Marketplace Discovery | MarketplaceDiscovery | marketplace-discovery | active | marketplace | — | — |
| Marketplace Entitlement Service | MarketplaceEntitlementService | marketplace-entitlement | active | marketplace | — | — |
| Marketplace Reporting | MarketplaceReporting | marketplace-reporting | active | marketplace | — | — |
| Network Firewall | NetworkFirewall | network-firewall | active | network-firewall | — | — |
| OAM | Oam | oam | active | oam | — | — |
| Payment Cryptography | PaymentCryptography | payment-cryptography | active | paymentcryptography | — | — |
| Payment Cryptography Data | PaymentCryptographyData | payment-cryptography-data | active | payment-cryptography-data | — | — |
| Pricing | Pricing | pricing | active | pricing | — | — |
| QuickSight | QuickSight | quicksight | active | quicksight | — | — |
| Redshift Serverless | RedshiftServerless | redshift-serverless | active | redshift-serverless | — | — |
| Rekognition | Rekognition | rekognition | active | rekognition | — | — |
| Resource Explorer 2 | ResourceExplorer2 | resource-explorer-2 | active | resource-explorer-2 | — | — |
| RUM | Rum | rum | active | rum | — | — |
| S3Vectors | S3Vectors | s3vectors | active | s3vectors | — | — |
| SecurityHub | SecurityHub | securityhub | active | securityhub | — | — |
| Service Catalog | ServiceCatalog | servicecatalog | active | servicecatalog | — | — |
| Service Quotas | ServiceQuotas | service-quotas | active | servicequotas | — | — |
| signer | Signer | signer | active | signer | — | — |
| Signin | Signin | signin | active | signin | — | — |
| SSO | Sso | sso | active | sso | — | — |
| SSO OIDC | SsoOidc | sso-oidc | active | sso-oidc | — | — |
| Timestream InfluxDB | TimestreamInfluxDB | timestream-influxdb | active | timestream-influxdb | — | — |
| Translate | Translate | translate | active | translate | — | — |

## Removed from the AWS SDK

| Service ID | Enum | CLI name | Lifecycle | floci | localstack-current | localstack-legacy |
| --- | --- | --- | --- | --- | --- | --- |
| ES | Es | es | removedFromAwsSdk | — | — | — |
| IoTAnalytics | IoTAnalytics | iotanalytics | removedFromAwsSdk | — | — | — |
| IoT Events | IoTEvents | iotevents | removedFromAwsSdk | — | — | — |
| IoT Events Data | IoTEventsData | iotevents-data | removedFromAwsSdk | — | — | — |
| QLDB | Qldb | qldb | removedFromAwsSdk | — | — | — |
| QLDB Session | QldbSession | qldb-session | removedFromAwsSdk | — | — | — |
| Elastic Transcoder | ElasticTranscoder | elastictranscoder | removedFromAwsSdk | — | elastictranscoder | — |

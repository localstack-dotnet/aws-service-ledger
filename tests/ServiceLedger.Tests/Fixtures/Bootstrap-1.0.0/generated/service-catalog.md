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

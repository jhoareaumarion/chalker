plugins {
    id("com.android.application")
    id("org.jetbrains.kotlin.android")
}
// The upload key comes from the environment: it is never in the repository.
val keyFile: String? = System.getenv("UPLOAD_KEYSTORE")
android {
    namespace = "proto"
    compileSdk = 36
    defaultConfig {
        applicationId = providers.gradleProperty("appId").getOrElse("eu.hoareaumarion.chalker")
        minSdk = 29
        targetSdk = 36
        versionCode = providers.gradleProperty("code").getOrElse("1").toInt()
        versionName = "0.0.$versionCode-proto"
        manifestPlaceholders["appAuthRedirectScheme"] = "eu.hoareaumarion.chalker"
    }
    if (keyFile != null) {
        signingConfigs.create("upload") {
            storeFile = file(keyFile)
            storePassword = System.getenv("UPLOAD_PASSWORD")
            keyAlias = "upload"
            keyPassword = System.getenv("UPLOAD_PASSWORD")
        }
        buildTypes.getByName("release").signingConfig = signingConfigs.getByName("upload")
    }
    compileOptions { sourceCompatibility = JavaVersion.VERSION_17; targetCompatibility = JavaVersion.VERSION_17 }
}
kotlin { compilerOptions { jvmTarget.set(org.jetbrains.kotlin.gradle.dsl.JvmTarget.JVM_17) } }
dependencies {
    implementation("androidx.core:core-ktx:1.17.0")
    implementation("androidx.browser:browser:1.9.0")
    implementation("com.google.androidbrowserhelper:androidbrowserhelper:2.6.2")
    implementation("net.openid:appauth:0.11.1")
}
